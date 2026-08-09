using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Abstractions.Persistence;

/// <summary>
/// Kullanıcı deposu.
/// </summary>
public interface IUserRepository : IRepository<User>
{
    /// <summary>Giriş kimliğine göre kullanıcıyı getirir; yoksa <c>null</c>.</summary>
    /// <param name="email">Giriş kimliği. Büyük/küçük harf ayrımı yapılmaz.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Sistemde hiç kullanıcı olup olmadığını söyler.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);
}
