using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiTaskNotifier.Infrastructure.Persistence.Repositories;

/// <summary>
/// <see cref="IUserRepository"/> uygulaması.
/// </summary>
public sealed class UserRepository : Repository<User>, IUserRepository
{
    /// <summary>Yeni bir <see cref="UserRepository"/> oluşturur.</summary>
    /// <param name="context">Veritabanı bağlamı.</param>
    public UserRepository(AppDbContext context) : base(context)
    {
    }

    /// <inheritdoc />
    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        // Sorgu normalleştirilmiş alan üzerinden yürür: veritabanı harf duyarlılığı
        // sağlayıcıdan sağlayıcıya değişir (SQLite ve PostgreSQL varsayılanda duyarlıdır),
        // e-posta ise duyarlı olmamalıdır.
        var normalized = User.Normalize(email);

        return Set.FirstOrDefaultAsync(user => user.Email == normalized, cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> AnyAsync(CancellationToken cancellationToken = default) =>
        Set.AnyAsync(cancellationToken);

    /// <inheritdoc />
    public async Task AddResetTokenAsync(
        PasswordResetToken token,
        CancellationToken cancellationToken = default) =>
        await Context.PasswordResetTokens.AddAsync(token, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public Task<PasswordResetToken?> GetResetTokenAsync(
        string tokenHash,
        CancellationToken cancellationToken = default) =>
        Context.PasswordResetTokens
            .Include(token => token.User)
            .FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

    /// <inheritdoc />
    public async Task InvalidateResetTokensAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var open = await Context.PasswordResetTokens
            .Where(token => token.UserId == userId && token.UsedAt == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var token in open)
        {
            token.UsedAt = now;
        }
    }
}
