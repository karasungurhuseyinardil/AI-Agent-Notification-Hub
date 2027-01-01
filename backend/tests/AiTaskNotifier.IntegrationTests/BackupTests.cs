using System.Net;
using AiTaskNotifier.Api.Endpoints;
using AiTaskNotifier.Application.Abstractions.Maintenance;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Infrastructure.Maintenance;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Microsoft.Data.Sqlite;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Veritabanı yedekleme. Zamanlanmış tur testlerde kapalı; yedek uç noktadan tetiklenir.
/// </summary>
public sealed class BackupTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public BackupTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedClient();
    }

    [Fact]
    public async Task Yedek_alinir_ve_listede_gorunur()
    {
        var response = await _client.PostJsonAsync("/api/backups", new { });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        var created = await response.ReadAsync<BackupFile>();
        created.FileName.ShouldStartWith("atn-");
        created.SizeBytes.ShouldBeGreaterThan(0);

        var list = await (await _client.GetAsync("/api/backups")).ReadAsync<BackupListResponse>();

        list.IsSupported.ShouldBeTrue();
        list.Items.ShouldContain(item => item.FileName == created.FileName);
    }

    [Theory]
    [InlineData(null, 1)] // hiç yedek yok
    [InlineData(-3000, 1)] // süresi çoktan geçmiş
    [InlineData(-600, 14 * 60)] // 10 saat önce alınmış, 14 saat kaldı
    [InlineData(600, 24 * 60)] // saat geri alınmış
    public void Ilk_yedek_son_yedegin_tarihine_gore_zamanlanir(int? lastBackupMinutes, int expectedMinutes)
    {
        var now = DateTimeOffset.UtcNow;
        var last = lastBackupMinutes is { } minutes ? now.AddMinutes(minutes) : (DateTimeOffset?)null;

        BackupSchedulerService.FirstDelay(last, now, TimeSpan.FromHours(24))
            .ShouldBe(TimeSpan.FromMinutes(expectedMinutes));
    }

    [Fact]
    public async Task Alinan_yedek_acilabilir_bir_veritabanidir()
    {
        // Görev önce yazılır: yedeğin gerçekten veri taşıdığını, boş bir dosya olmadığını
        // ancak içindeki satırı okuyarak doğrulayabiliriz.
        var title = $"Yedeklenecek görev {Guid.NewGuid():N}";
        (await _client.PostJsonAsync("/api/tasks", new { title })).EnsureSuccessStatusCode();

        var created = await (await _client.PostJsonAsync("/api/backups", new { })).ReadAsync<BackupFile>();
        var path = Path.Combine(_factory.BackupDirectory, created.FileName);

        File.Exists(path).ShouldBeTrue();

        using var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM TaskRuns WHERE Title = $title";
        command.Parameters.AddWithValue("$title", title);

        Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture)
            .ShouldBe(1);
    }

    [Fact]
    public async Task Indirme_dizin_disina_cikan_adi_reddeder()
    {
        // Yol birleştirmesi doğrudan yapılsaydı bu ad yedek dizininin dışındaki bir dosyayı
        // okuturdu; ad listeden doğrulandığı için 404 dönmeli.
        var response = await _client.GetAsync("/api/backups/..%2F..%2Fappsettings.json");

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Indirme_alinan_yedegi_dondurur()
    {
        var created = await (await _client.PostJsonAsync("/api/backups", new { })).ReadAsync<BackupFile>();

        var response = await _client.GetAsync($"/api/backups/{created.FileName}");
        response.EnsureSuccessStatusCode();

        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Length.ShouldBe((int)created.SizeBytes);

        // SQLite dosyasının imzası: "SQLite format 3\0".
        System.Text.Encoding.ASCII.GetString(bytes, 0, 15).ShouldBe("SQLite format 3");
    }

    [Fact]
    public async Task Yedek_ucu_yalnizca_yonetici_yetkisiyle_acilir()
    {
        var key = await (await _client.PostJsonAsync(
                "/api/api-keys",
                new { name = "yedek testi", scopes = "TaskRead" }))
            .ReadAsync<ApiKeyCreated>();

        using var limited = _factory.CreateAuthenticatedClient(key.Key);

        (await limited.GetAsync("/api/backups")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await limited.PostJsonAsync("/api/backups", new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    /// <summary>Anahtar oluşturma yanıtının bu testte gereken tek alanı.</summary>
    private sealed record ApiKeyCreated(string Key);
}
