using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Application.Contracts.Auth;
using AiTaskNotifier.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Application.Features.Auth;

/// <summary>
/// Panel oturumu kullanım senaryolarının uygulaması.
/// </summary>
public sealed class AuthService : IAuthService
{
    /// <summary>Bu sayıda art arda hatalı denemeden sonra hesap geçici olarak kilitlenir.</summary>
    public const int MaxFailedAttempts = 10;

    /// <summary>Kilit süresi.</summary>
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwords;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<AuthService> _logger;

    /// <summary>Yeni bir <see cref="AuthService"/> oluşturur.</summary>
    /// <param name="users">Kullanıcı deposu.</param>
    /// <param name="passwords">Parola türetici.</param>
    /// <param name="unitOfWork">İş birimi.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="logger">Günlükçü.</param>
    public AuthService(
        IUserRepository users,
        IPasswordHasher passwords,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ILogger<AuthService> logger)
    {
        _users = users;
        _passwords = passwords;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<CurrentUserResponse?> SignInAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var now = _clock.UtcNow;
        var user = await _users.GetByEmailAsync(request.Email, cancellationToken).ConfigureAwait(false);

        if (user is null)
        {
            // Var olmayan kullanıcıda da parola türetmesi çalıştırılır. Aksi hâlde yanıt
            // süresi "bu e-posta kayıtlı mı" sorusunu cevaplardı.
            _passwords.Verify(request.Password, DummyHash);
            _logger.LogWarning("Bilinmeyen kullanıcı ile giriş denemesi.");
            return null;
        }

        if (!user.CanSignInAt(now))
        {
            _logger.LogWarning("Kilitli ya da pasif hesapta giriş denemesi: {UserId}.", user.Id);
            return null;
        }

        if (!_passwords.Verify(request.Password, user.PasswordHash))
        {
            user.FailedLoginCount++;

            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockedUntil = now.Add(LockoutDuration);
                user.FailedLoginCount = 0;

                _logger.LogWarning(
                    "Hesap {Duration} dakika kilitlendi (art arda {Attempts} hatalı deneme): {UserId}.",
                    LockoutDuration.TotalMinutes,
                    MaxFailedAttempts,
                    user.Id);
            }

            _users.Update(user);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return null;
        }

        // Yanıt bir önceki girişi taşır: kullanıcı "en son ne zaman girmiştim" sorusunu
        // bu girişin kendisiyle ezilmeden görebilsin.
        var previousLogin = user.LastLoginAt;

        user.LastLoginAt = now;
        user.FailedLoginCount = 0;
        user.LockedUntil = null;

        _users.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Giriş yapıldı: {Email} ({UserId}).", user.Email, user.Id);

        return new CurrentUserResponse(user.Id, user.Email, user.DisplayName, user.Role, previousLogin);
    }

    /// <inheritdoc />
    public Task<bool> IsLoginRequiredAsync(CancellationToken cancellationToken = default) =>
        _users.AnyAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<CurrentUserResponse?> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);

        return user is null || !user.CanSignInAt(_clock.UtcNow)
            ? null
            : new CurrentUserResponse(user.Id, user.Email, user.DisplayName, user.Role, user.LastLoginAt);
    }

    /// <inheritdoc />
    public async Task ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await _users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false)
                   ?? throw new NotFoundException("Kullanıcı", userId);

        if (!_passwords.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw new BadRequestException("Mevcut parola yanlış.");
        }

        user.PasswordHash = _passwords.Hash(request.NewPassword);

        _users.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogWarning("Parola değiştirildi: {UserId}.", user.Id);
    }

    /// <summary>
    /// Kullanıcı bulunamadığında zaman eşitlemesi için doğrulanan sahte türetme.
    /// Gerçek bir parolaya ait değildir; yalnızca PBKDF2'nin aynı tur sayısıyla çalışmasını sağlar.
    /// </summary>
    private const string DummyHash =
        "pbkdf2-sha256$600000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";
}
