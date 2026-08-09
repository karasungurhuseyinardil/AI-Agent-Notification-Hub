using AiTaskNotifier.Domain.Common;

namespace AiTaskNotifier.Application.Abstractions.Persistence;

/// <summary>
/// Tüm varlıklar için ortak temel işlemler. Yazma işlemleri
/// <see cref="IUnitOfWork.SaveChangesAsync"/> çağrılana kadar kalıcı olmaz.
/// </summary>
/// <typeparam name="TEntity">Depo tarafından yönetilen varlık türü.</typeparam>
public interface IRepository<TEntity>
    where TEntity : BaseEntity
{
    /// <summary>Kimliğe göre tek kayıt getirir.</summary>
    /// <param name="id">Aranan kimlik.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Tüm kayıtları getirir.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<TEntity>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Yeni kayıt ekler.</summary>
    /// <param name="entity">Eklenecek varlık.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);

    /// <summary>Var olan kaydı güncellenmiş olarak işaretler.</summary>
    /// <param name="entity">Güncellenen varlık.</param>
    void Update(TEntity entity);

    /// <summary>Kaydı siler.</summary>
    /// <param name="entity">Silinecek varlık.</param>
    void Remove(TEntity entity);
}
