using AiTaskNotifier.Application.Abstractions.Persistence;

namespace AiTaskNotifier.Infrastructure.Persistence;

/// <summary>
/// <see cref="IUnitOfWork"/> uygulaması. Tüm depolar aynı <see cref="AppDbContext"/>
/// örneğini paylaştığı için tek <c>SaveChanges</c> hepsini tek transaction'da yazar.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    /// <summary>Yeni bir <see cref="UnitOfWork"/> oluşturur.</summary>
    /// <param name="context">Veritabanı bağlamı.</param>
    public UnitOfWork(AppDbContext context) => _context = context;

    /// <inheritdoc />
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);
}
