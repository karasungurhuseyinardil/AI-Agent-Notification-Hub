using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace AiTaskNotifier.Infrastructure.Persistence.Repositories;

/// <summary>
/// Ortak depo işlemlerinin EF Core uygulaması.
/// </summary>
/// <typeparam name="TEntity">Varlık türü.</typeparam>
public class Repository<TEntity> : IRepository<TEntity>
    where TEntity : BaseEntity
{
    /// <summary>Yeni bir <see cref="Repository{TEntity}"/> oluşturur.</summary>
    /// <param name="context">Veritabanı bağlamı.</param>
    protected Repository(AppDbContext context)
    {
        Context = context;
        Set = context.Set<TEntity>();
    }

    /// <summary>Veritabanı bağlamı.</summary>
    protected AppDbContext Context { get; }

    /// <summary>Varlık kümesi.</summary>
    protected DbSet<TEntity> Set { get; }

    /// <inheritdoc />
    public virtual Task<TEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Set.FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<TEntity>> ListAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public virtual async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default) =>
        await Set.AddAsync(entity, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    /// <remarks>
    /// Varlık zaten izleniyorsa hiçbir şey yapılmaz: değişiklikler değişiklik izleyicisi
    /// tarafından zaten yakalanır. İzlenen bir grafta <c>DbSet.Update</c> çağırmak,
    /// koleksiyona yeni eklenmiş alt kayıtları (ör. durum geçmişi satırı) <c>Added</c> yerine
    /// <c>Modified</c> işaretler ve kayıt olmayan satır güncellenmeye çalışıldığı için
    /// <c>DbUpdateConcurrencyException</c> fırlatır.
    /// </remarks>
    public virtual void Update(TEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        if (Context.Entry(entity).State == EntityState.Detached)
        {
            Set.Update(entity);
        }
    }

    /// <inheritdoc />
    public virtual void Remove(TEntity entity) => Set.Remove(entity);
}
