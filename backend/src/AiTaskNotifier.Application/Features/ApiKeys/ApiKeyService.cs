using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Application.Contracts.ApiKeys;
using AiTaskNotifier.Application.Mapping;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Application.Features.ApiKeys;

/// <summary>
/// API anahtarı kullanım senaryolarının uygulaması.
/// Ham anahtar hiçbir zaman kalıcı hâle getirilmez.
/// </summary>
public sealed class ApiKeyService : IApiKeyService
{
    private readonly IApiKeyRepository _apiKeys;
    private readonly IUserRepository _users;
    private readonly IApiKeyHasher _hasher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<ApiKeyService> _logger;

    /// <summary>Yeni bir <see cref="ApiKeyService"/> oluşturur.</summary>
    /// <param name="apiKeys">Anahtar deposu.</param>
    /// <param name="users">Kullanıcı deposu; anahtar sahibinin hâlâ etkin olduğu doğrulanır.</param>
    /// <param name="hasher">Anahtar üretici/hash'leyici.</param>
    /// <param name="unitOfWork">İş birimi.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="logger">Günlükçü.</param>
    public ApiKeyService(
        IApiKeyRepository apiKeys,
        IUserRepository users,
        IApiKeyHasher hasher,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ILogger<ApiKeyService> logger)
    {
        _apiKeys = apiKeys;
        _users = users;
        _hasher = hasher;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<CreatedApiKeyResponse> CreateAsync(
        CreateApiKeyRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var rawKey = _hasher.GenerateKey();

        var apiKey = new ApiKey
        {
            Name = request.Name.Trim(),
            KeyHash = _hasher.Hash(rawKey),
            Last4 = rawKey[^4..],
            Scopes = request.Scopes ?? ApiKeyScope.Agent,
            ExpiresAt = request.ExpiresAt,
        };

        await _apiKeys.AddAsync(apiKey, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Yeni API anahtarı oluşturuldu: {Name} ({Id}).", apiKey.Name, apiKey.Id);

        return new CreatedApiKeyResponse(
            apiKey.Id,
            apiKey.Name,
            rawKey,
            apiKey.Scopes,
            apiKey.ExpiresAt,
            apiKey.CreatedAt);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApiKeyResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        var keys = await _apiKeys.ListAsync(cancellationToken).ConfigureAwait(false);
        return [.. keys.OrderByDescending(key => key.CreatedAt).Select(key => key.ToResponse())];
    }

    /// <inheritdoc />
    public async Task RevokeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var apiKey = await _apiKeys.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                     ?? throw new NotFoundException("API anahtarı", id);

        apiKey.IsActive = false;
        apiKey.RevokedAt = _clock.UtcNow;

        _apiKeys.Update(apiKey);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogWarning("API anahtarı iptal edildi: {Name} ({Id}).", apiKey.Name, apiKey.Id);
    }

    /// <inheritdoc />
    public async Task<ApiKey?> AuthenticateAsync(string rawKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawKey))
        {
            return null;
        }

        var hash = _hasher.Hash(rawKey.Trim());
        var apiKey = await _apiKeys.GetByHashAsync(hash, cancellationToken).ConfigureAwait(false);

        if (apiKey is null || !apiKey.IsUsableAt(_clock.UtcNow))
        {
            return null;
        }

        // Pasife alınmış hesabın anahtarı da geçersizdir. Aksi hâlde erişimi kesilen
        // kullanıcının agent'ı görev açmaya ve bildirim göndermeye devam ederdi;
        // hesabı kapatmak yalnızca panel girişini engellemiş olurdu.
        if (apiKey.OwnerUserId is { } ownerId)
        {
            var owner = await _users.GetByIdAsync(ownerId, cancellationToken).ConfigureAwait(false);

            // Yalnızca hesabın etkin olup olmadığına bakılır, kilidine değil: kilit
            // hatalı parola denemelerinin sayacıdır ve panel girişini korur. Anahtarı da
            // düşürseydi, birinin parolayı yanlış girmesi çalışan agent'ları durdururdu.
            if (owner is null || !owner.IsActive)
            {
                _logger.LogWarning(
                    "Pasif hesabın anahtarıyla istek reddedildi: {ApiKeyId}.",
                    apiKey.Id);

                return null;
            }
        }

        // Her istekte yazmamak için son kullanım bilgisi dakikada bir tazelenir.
        var now = _clock.UtcNow;

        if (apiKey.LastUsedAt is null || now - apiKey.LastUsedAt.Value > TimeSpan.FromMinutes(1))
        {
            apiKey.LastUsedAt = now;
            _apiKeys.Update(apiKey);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return apiKey;
    }
}
