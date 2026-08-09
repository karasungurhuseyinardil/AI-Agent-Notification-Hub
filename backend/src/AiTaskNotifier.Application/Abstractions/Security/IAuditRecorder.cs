namespace AiTaskNotifier.Application.Abstractions.Security;

/// <summary>
/// Durum değiştiren işlemleri denetim günlüğüne yazar.
/// </summary>
public interface IAuditRecorder
{
    /// <summary>
    /// Denetim kaydı ekler. Kayıt, çağıranın <c>SaveChangesAsync</c>'i ile birlikte kalıcı olur.
    /// </summary>
    /// <param name="action">İşlem adı (ör. "TaskRun.Create").</param>
    /// <param name="entityType">Etkilenen varlık türü.</param>
    /// <param name="entityId">Etkilenen varlık kimliği.</param>
    /// <param name="detail">Serbest biçimli ayrıntı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task RecordAsync(
        string action,
        string? entityType = null,
        Guid? entityId = null,
        string? detail = null,
        CancellationToken cancellationToken = default);
}
