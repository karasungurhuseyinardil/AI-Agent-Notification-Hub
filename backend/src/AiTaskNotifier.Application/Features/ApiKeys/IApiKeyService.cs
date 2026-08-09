using AiTaskNotifier.Application.Contracts.ApiKeys;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Features.ApiKeys;

/// <summary>
/// API anahtarı yönetimi ve doğrulaması.
/// </summary>
public interface IApiKeyService
{
    /// <summary>Yeni anahtar üretir. Ham değer yalnızca bu çağrının yanıtında döner.</summary>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<CreatedApiKeyResponse> CreateAsync(CreateApiKeyRequest request, CancellationToken cancellationToken = default);

    /// <summary>Tanımlı anahtarları maskeli döner.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<ApiKeyResponse>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Anahtarı iptal eder.</summary>
    /// <param name="id">Anahtar kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task RevokeAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ham anahtarı doğrular ve son kullanım zamanını tazeler.
    /// Kimlik doğrulama katmanı tarafından her istekte çağrılır.
    /// </summary>
    /// <param name="rawKey">İstemcinin gönderdiği ham anahtar.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>Geçerliyse anahtar kaydı; değilse <see langword="null"/>.</returns>
    Task<ApiKey?> AuthenticateAsync(string rawKey, CancellationToken cancellationToken = default);
}
