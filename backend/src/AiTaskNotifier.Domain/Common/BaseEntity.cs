namespace AiTaskNotifier.Domain.Common;

/// <summary>
/// Tüm kalıcı varlıkların ortak atası. Kimlik üretimi client tarafında yapılır,
/// böylece kayıt veritabanına yazılmadan önce de referans verilebilir.
/// </summary>
public abstract class BaseEntity
{
    /// <summary>Varlığın birincil anahtarı.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();
}
