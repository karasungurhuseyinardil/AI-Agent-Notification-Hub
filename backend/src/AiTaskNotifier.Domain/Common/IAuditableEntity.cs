namespace AiTaskNotifier.Domain.Common;

/// <summary>
/// Oluşturma/güncelleme zaman damgası tutan varlıkları işaretler.
/// Zaman damgaları <c>DbContext.SaveChanges</c> sırasında merkezî olarak set edilir.
/// </summary>
public interface IAuditableEntity
{
    /// <summary>Kaydın oluşturulma anı (UTC).</summary>
    DateTimeOffset CreatedAt { get; set; }

    /// <summary>Kaydın son güncellenme anı (UTC).</summary>
    DateTimeOffset? UpdatedAt { get; set; }
}
