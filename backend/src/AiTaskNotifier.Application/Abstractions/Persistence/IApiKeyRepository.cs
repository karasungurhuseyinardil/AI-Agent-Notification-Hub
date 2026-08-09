using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Abstractions.Persistence;

/// <summary>
/// API anahtarlarına erişim.
/// </summary>
public interface IApiKeyRepository : IRepository<ApiKey>
{
    /// <summary>Hash değerine göre anahtar arar.</summary>
    /// <param name="keyHash">Ham anahtarın SHA-256 hash'i.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<ApiKey?> GetByHashAsync(string keyHash, CancellationToken cancellationToken = default);

    /// <summary>Herhangi bir anahtar tanımlı mı.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);
}
