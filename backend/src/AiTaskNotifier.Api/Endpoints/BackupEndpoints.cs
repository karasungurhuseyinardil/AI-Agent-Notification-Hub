using AiTaskNotifier.Api.Filters;
using AiTaskNotifier.Application.Abstractions.Maintenance;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Veritabanı yedekleme uç noktaları.
/// </summary>
/// <remarks>
/// Yedek dosyası veritabanının tamamıdır: görevler, denetim kaydı, parola özetleri ve API
/// anahtarı özetleri dâhil. Bu yüzden grup <see cref="AuthorizationPolicies.Admin"/> ve
/// kullanıcı tanımlı kurulumlarda aktif <see cref="Domain.Enums.UserRole.Admin"/> rolü ister;
/// görev okuma yetkisi olan bir anahtar ya da üye hesabı buradan veri çekemez.
/// </remarks>
public static class BackupEndpoints
{
    /// <summary>Yedekleme uç noktalarını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapBackupEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var group = app.MapGroup("/api/backups")
            .WithTags("Backups")
            .RequireRateLimiting(RateLimitPolicies.PerApiKey)
            .RequireAuthorization(AuthorizationPolicies.Admin)
            .AddEndpointFilter<SystemAdminFilter>();

        group.MapGet("/", List)
            .WithName("ListBackups")
            .WithSummary("Alınmış yedekleri listeler")
            .Produces<BackupListResponse>();

        group.MapPost("/", CreateAsync)
            .WithName("CreateBackup")
            .WithSummary("Veritabanının anlık görüntüsünü alır")
            .WithDescription(
                "Yalnızca SQLite kurulumlarında çalışır. PostgreSQL'de yedek sağlayıcının " +
                "anlık görüntüsüyle alınır ve bu uç nokta 400 döner.")
            .Produces<BackupFile>(StatusCodes.Status201Created);

        group.MapGet("/{fileName}", Download)
            .WithName("DownloadBackup")
            .WithSummary("Yedek dosyasını indirir")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static Ok<BackupListResponse> List(IDatabaseBackupService backups) =>
        TypedResults.Ok(new BackupListResponse(backups.IsSupported, backups.Directory, backups.List()));

    private static async Task<Created<BackupFile>> CreateAsync(
        IDatabaseBackupService backups,
        CancellationToken cancellationToken)
    {
        var created = await backups.CreateAsync(cancellationToken).ConfigureAwait(false);
        return TypedResults.Created($"/api/backups/{created.FileName}", created);
    }

    private static Results<FileStreamHttpResult, NotFound> Download(
        string fileName,
        IDatabaseBackupService backups)
    {
        var stream = backups.OpenRead(fileName);

        return stream is null
            ? TypedResults.NotFound()
            : TypedResults.File(stream, "application/octet-stream", fileName);
    }
}

/// <summary>Yedek listesi yanıtı.</summary>
/// <param name="IsSupported">Bu kurulumda uygulama içinden yedek alınabiliyor mu.</param>
/// <param name="Directory">Yedeklerin yazıldığı dizin.</param>
/// <param name="Items">Yeniden eskiye doğru yedekler.</param>
public sealed record BackupListResponse(
    bool IsSupported,
    string Directory,
    IReadOnlyList<BackupFile> Items);
