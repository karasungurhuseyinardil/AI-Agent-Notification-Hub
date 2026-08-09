using AiTaskNotifier.Domain.Common;

namespace AiTaskNotifier.Domain.Entities;

/// <summary>
/// Durum değiştiren isteklerin denetim kaydı.
/// </summary>
public sealed class AuditLog : BaseEntity
{
    /// <summary>Yapılan işlem (ör. "TaskRun.Create").</summary>
    public required string Action { get; set; }

    /// <summary>Etkilenen varlık türü.</summary>
    public string? EntityType { get; set; }

    /// <summary>Etkilenen varlığın kimliği.</summary>
    public Guid? EntityId { get; set; }

    /// <summary>İşlemi yapan API anahtarının kimliği.</summary>
    public Guid? ApiKeyId { get; set; }

    /// <summary>İşlemi yapan API anahtarının adı (anahtar silinse de iz kalsın diye).</summary>
    public string? ApiKeyName { get; set; }

    /// <summary>İsteğin geldiği IP adresi.</summary>
    public string? IpAddress { get; set; }

    /// <summary>Serbest biçimli ayrıntı.</summary>
    public string? Detail { get; set; }

    /// <summary>Kayıt anı (UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
