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

    /// <summary>Parola sıfırlama belirtecini kaydeder.</summary>
    /// <param name="token">Belirteç kaydı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task AddResetTokenAsync(PasswordResetToken token, CancellationToken cancellationToken = default);

    /// <summary>Özetine göre sıfırlama belirtecini getirir; yoksa <c>null</c>.</summary>
    /// <param name="tokenHash">Ham belirtecin SHA-256 özeti.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<PasswordResetToken?> GetResetTokenAsync(string tokenHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kullanıcının kullanılmamış tüm sıfırlama belirteçlerini geçersiz kılar.
    /// </summary>
    /// <remarks>
    /// Yeni bağlantı istendiğinde ve parola değiştiğinde çağrılır: aynı anda birden fazla
    /// geçerli belirteç dolaşımda kalırsa, eski bir e-postaya erişen biri parolayı
    /// yenisinden sonra da değiştirebilirdi.
    /// </remarks>
    /// <param name="userId">Kullanıcı kimliği.</param>
    /// <param name="now">İşlem anı (UTC).</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task InvalidateResetTokensAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}
