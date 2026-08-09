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
    public Task<ApiKey?> GetByHashAsync(string keyHash, CancellationToken cancellationToken = default) =>
        Set.FirstOrDefaultAsync(apiKey => apiKey.KeyHash == keyHash, cancellationToken);

    /// <inheritdoc />
    public Task<bool> AnyAsync(CancellationToken cancellationToken = default) =>
        Set.AnyAsync(cancellationToken);
}
