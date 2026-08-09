using System.Net;
using AiTaskNotifier.Application.Contracts.ApiKeys;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Kimlik doğrulama ve yetki sınırlarının davranışı.
/// </summary>
public sealed class SecurityTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _admin;

    public SecurityTests(ApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateAuthenticatedClient();
    }

    private async Task<CreatedApiKeyResponse> CreateKeyAsync(string scopes)
    {
        var response = await _admin.PostJsonAsync(
            "/api/api-keys",
            new { name = $"test-{scopes}-{Guid.NewGuid():N}", scopes });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await response.ReadAsync<CreatedApiKeyResponse>();
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    [InlineData("/api/meta")]
    public async Task Acik_uc_noktalar_anahtar_istemez(string url)
    {
        using var anonymous = _factory.CreateClient();

        (await anonymous.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Gecersiz_anahtar_401_doner()
    {
        using var client = _factory.CreateAuthenticatedClient("atn_bu_anahtar_yok");

        (await client.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Ham_anahtar_yalnizca_uretim_yanitinda_doner()
    {
        var created = await CreateKeyAsync("Agent");

        created.Key.ShouldStartWith("atn_");

        var listed = await (await _admin.GetAsync("/api/api-keys")).ReadAsync<IReadOnlyList<ApiKeyResponse>>();
        listed.ShouldContain(key => key.Id == created.Id);

        // Ham anahtar listede hiçbir biçimde görünmemeli.
        listed.ShouldAllBe(key => !key.MaskedKey.Contains(created.Key, StringComparison.Ordinal));
        listed.First(key => key.Id == created.Id).MaskedKey.ShouldBe($"atn_****{created.Key[^4..]}");
    }

    [Fact]
    public async Task Yalnizca_okuma_yetkisi_yazmaya_izin_vermez()
    {
        var created = await CreateKeyAsync("TaskRead");
        using var reader = _factory.CreateAuthenticatedClient(created.Key);

        (await reader.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await reader.PostJsonAsync("/api/tasks", new { title = "x" })).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Agent_yetkisi_yonetim_uc_noktalarina_erisemez()
    {
        var created = await CreateKeyAsync("Agent");
        using var agent = _factory.CreateAuthenticatedClient(created.Key);

        (await agent.PostJsonAsync("/api/tasks", new { title = "x" })).StatusCode
            .ShouldBe(HttpStatusCode.Created);
        (await agent.GetAsync("/api/api-keys")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Iptal_edilen_anahtar_derhal_gecersizlesir()
    {
        var created = await CreateKeyAsync("Agent");
        using var agent = _factory.CreateAuthenticatedClient(created.Key);

        (await agent.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await _admin.DeleteAsync($"/api/api-keys/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await agent.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Bozuk_json_400_doner()
    {
        using var content = new StringContent("{bu json değil", System.Text.Encoding.UTF8, "application/json");

        (await _admin.PostAsync("/api/tasks", content)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Gecmis_tarihli_son_kullanma_422_doner()
    {
        var response = await _admin.PostJsonAsync("/api/api-keys", new
        {
            name = "süresi geçmiş",
            expiresAt = DateTimeOffset.UtcNow.AddDays(-1),
        });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }
}
