using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Infrastructure.Security;

/// <summary>
/// Denetim kayıtlarını veritabanına yazar. Kayıt, çağıranın iş birimiyle aynı
/// transaction'da kalıcı olur.
/// </summary>
public sealed class AuditRecorder : IAuditRecorder
{
    private const int MaxDetailLength = 2000;

    private readonly IAuditLogRepository _auditLogs;
    private readonly ICurrentActor _actor;
    private readonly IDateTimeProvider _clock;

    /// <summary>Yeni bir <see cref="AuditRecorder"/> oluşturur.</summary>
    /// <param name="auditLogs">Denetim kaydı deposu.</param>
    /// <param name="actor">İsteği yapan taraf.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    public AuditRecorder(IAuditLogRepository auditLogs, ICurrentActor actor, IDateTimeProvider clock)
    {
        _auditLogs = auditLogs;
        _actor = actor;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task RecordAsync(
        string action,
        string? entityType = null,
        Guid? entityId = null,
        string? detail = null,
        CancellationToken cancellationToken = default)
    {
        var entry = new AuditLog
        {
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            ApiKeyId = _actor.ApiKeyId,
            ApiKeyName = _actor.ApiKeyName,
            IpAddress = _actor.IpAddress,
            Detail = Truncate(detail),
            CreatedAt = _clock.UtcNow,
        };

        await _auditLogs.AddAsync(entry, cancellationToken).ConfigureAwait(false);
    }

    private static string? Truncate(string? value) =>
        value is null || value.Length <= MaxDetailLength ? value : value[..MaxDetailLength];
}
