using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiTaskNotifier.Infrastructure.Persistence.Repositories;

/// <summary>
/// <see cref="IApiKeyRepository"/> uygulaması.
/// </summary>
public sealed class ApiKeyRepository : Repository<ApiKey>, IApiKeyRepository
{
    /// <summary>Yeni bir <see cref="ApiKeyRepository"/> oluşturur.</summary>
    /// <param name="context">Veritabanı bağlamı.</param>
    public ApiKeyRepository(AppDbContext context) : base(context)
    {
    }

    /// <inheritdoc />
    /// <remarks>
    /// Sahiplik filtresini bilerek atlar: bu sorgu kimlik doğrulamanın kendisidir ve o
    /// anda isteğin hangi kullanıcıya ait olduğu henüz bilinmiyor. Filtre uygulansaydı
    /// anahtar hiçbir zaman bulunamaz, doğrulama kalıcı olarak başarısız olurdu.
    /// </remarks>
    public Task<ApiKey?> GetByHashAsync(string keyHash, CancellationToken cancellationToken = default) =>
        Set.IgnoreQueryFilters().FirstOrDefaultAsync(apiKey => apiKey.KeyHash == keyHash, cancellationToken);

    /// <inheritdoc />
    /// <remarks>Açılış kontrolü; herhangi bir kullanıcının anahtarı yeterlidir.</remarks>
    public Task<bool> AnyAsync(CancellationToken cancellationToken = default) =>
        Set.IgnoreQueryFilters().AnyAsync(cancellationToken);
}
