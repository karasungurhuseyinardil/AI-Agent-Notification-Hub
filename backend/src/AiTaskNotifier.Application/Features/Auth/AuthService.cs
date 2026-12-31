using System.Security.Cryptography;
using System.Text;
using AiTaskNotifier.Application.Abstractions.Email;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Application.Contracts.Auth;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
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
    private readonly IRegistrationGate _registration;
    private readonly IPasswordResetNotifier _resetNotifier;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<AuthService> _logger;

    /// <summary>Yeni bir <see cref="AuthService"/> oluşturur.</summary>
    /// <param name="users">Kullanıcı deposu.</param>
    /// <param name="passwords">Parola türetici.</param>
    /// <param name="registration">Kaydın açık olup olmadığını söyleyen ayar.</param>
    /// <param name="resetNotifier">Sıfırlama bağlantısını gönderen bileşen.</param>
    /// <param name="unitOfWork">İş birimi.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="logger">Günlükçü.</param>
    public AuthService(
        IUserRepository users,
        IPasswordHasher passwords,
        IRegistrationGate registration,
        IPasswordResetNotifier resetNotifier,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ILogger<AuthService> logger)
    {
        _users = users;
        _passwords = passwords;
        _registration = registration;
        _resetNotifier = resetNotifier;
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
    public async Task<bool> IsRegistrationOpenAsync(CancellationToken cancellationToken = default) =>
        // Kullanıcısız kurulumda kayıt kapalıdır. Açık olsaydı, taşınabilir exe'yi açan
        // birinin yaptığı ilk kayıt paneli giriş kipine geçirir ve o ana kadar sorunsuz
        // çalışan kurulum aniden parola istemeye başlardı.
        _registration.IsEnabled && await _users.AnyAsync(cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public bool IsPasswordResetEnabled => _resetNotifier.IsEnabled;

    /// <inheritdoc />
    public async Task<CurrentUserResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!await IsRegistrationOpenAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new BadRequestException("Kayıt kapalı. Hesabınızı yöneticiden isteyin.");
        }

        var email = User.Normalize(request.Email);
        var existing = await _users.GetByEmailAsync(email, cancellationToken).ConfigureAwait(false);

        if (existing is not null)
        {
            throw new BadRequestException("Bu e-posta ile bir hesap zaten var.");
        }

        var user = new User
        {
            Email = email,
            PasswordHash = _passwords.Hash(request.Password),
            DisplayName = ResolveDisplayName(request.DisplayName, email),

            // Rol istekten okunmaz. Okunsaydı herkes kendini yönetici ilan eder ve
            // kullanıcı yönetimi ekranı herkese açılırdı.
            Role = UserRole.Member,
        };

        await _users.AddAsync(user, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Yeni kayıt: {Email} ({UserId}).", user.Email, user.Id);

        return new CurrentUserResponse(user.Id, user.Email, user.DisplayName, user.Role, null);
    }

    /// <inheritdoc />
    public async Task RequestPasswordResetAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!_resetNotifier.IsEnabled)
        {
            throw new BadRequestException("Parola sıfırlama yapılandırılmamış. Yöneticinizden yardım isteyin.");
        }

        var now = _clock.UtcNow;
        var user = await _users.GetByEmailAsync(request.Email, cancellationToken).ConfigureAwait(false);

        // Bilinmeyen ya da pasif hesapta sessizce çıkılır; çağıran taraf yine 204 alır.
        // Farklı davranmak, uç noktayı "bu e-posta kayıtlı mı" sorgusuna dönüştürürdü.
        if (user is null || !user.IsActive)
        {
            _logger.LogInformation("Bilinmeyen ya da pasif hesap için sıfırlama isteği alındı.");
            return;
        }

        // Önceki bağlantılar geçersizleşir: aynı anda birden çok geçerli belirteç
        // dolaşımdaysa, eski bir e-postaya erişen biri en yeni sıfırlamayı da ezebilirdi.
        await _users.InvalidateResetTokensAsync(user.Id, now, cancellationToken).ConfigureAwait(false);

        var rawToken = GenerateToken();

        await _users
            .AddResetTokenAsync(
                new PasswordResetToken
                {
                    UserId = user.Id,
                    TokenHash = HashToken(rawToken),
                    ExpiresAt = now.Add(_resetNotifier.TokenLifetime),
                    CreatedAt = now,
                },
                cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Gönderim kayıttan sonra: e-posta gidip belirteç kaydedilmemiş olsaydı, kullanıcı
        // elindeki bağlantının neden çalışmadığını hiç anlayamazdı. Gönderim hatası istemciye
        // 500 olarak yansıtılmaz: aksi hâlde hata yalnızca kayıtlı hesaplarda çıkacağı için
        // e-posta varlığı sorgulanabilir hâle gelirdi.
        try
        {
            await _resetNotifier
                .SendAsync(user.Email, user.DisplayName, rawToken, cancellationToken)
                .ConfigureAwait(false);

            _logger.LogInformation("Parola sıfırlama bağlantısı gönderildi: {UserId}.", user.Id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Parola sıfırlama e-postası gönderilemedi: {UserId}.", user.Id);
        }
    }

    /// <inheritdoc />
    public async Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var now = _clock.UtcNow;

        var token = await _users
            .GetResetTokenAsync(HashToken(request.Token), cancellationToken)
            .ConfigureAwait(false);

        // Tek bir hata mesajı: "böyle bir belirteç yok" ile "süresi dolmuş" ayrımı
        // saldırgana geçerli belirteç aramada geri bildirim verirdi.
        if (token?.User is null || !token.IsUsableAt(now) || !token.User.IsActive)
        {
            throw new BadRequestException("Bağlantı geçersiz ya da süresi dolmuş. Yeni bir sıfırlama isteyin.");
        }

        var user = token.User;

        user.PasswordHash = _passwords.Hash(request.NewPassword);

        // Sıfırlama aynı zamanda kilidi açar: parolasını unutup hesabı kilitleyen kullanıcı
        // 15 dakika daha beklemek zorunda kalmasın.
        user.FailedLoginCount = 0;
        user.LockedUntil = null;

        token.UsedAt = now;

        _users.Update(user);
        await _users.InvalidateResetTokensAsync(user.Id, now, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogWarning("Parola sıfırlama bağlantısıyla değiştirildi: {UserId}.", user.Id);
    }

    /// <summary>Ad verilmemişse e-postanın kullanıcı adı kısmını görünen ad yapar.</summary>
    private static string ResolveDisplayName(string? displayName, string email)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName.Trim();
        }

        var separator = email.IndexOf('@', StringComparison.Ordinal);
        return separator > 0 ? email[..separator] : email;
    }

    /// <summary>Tahmin edilemez, URL güvenli bir sıfırlama belirteci üretir.</summary>
    private static string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);

        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    /// <summary>
    /// Belirtecin saklanacak özetini üretir. Parola türetmesindeki gibi yavaşlatmaya gerek
    /// yok: değer 256 bit rastgelelikten geliyor, sözlük saldırısına açık bir giriş uzayı
    /// taşımıyor.
    /// </summary>
    private static string HashToken(string rawToken) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim())));

    /// <inheritdoc />
    public async Task<CurrentUserResponse?> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);

        return user is null || !user.CanSignInAt(_clock.UtcNow)
            ? null
            : new CurrentUserResponse(user.Id, user.Email, user.DisplayName, user.Role, user.LastLoginAt);
    }

    /// <inheritdoc />
    public async Task<string?> GetSessionStampAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);

        return user is null || !user.CanSignInAt(_clock.UtcNow)
            ? null
            : ComputeSessionStamp(user.PasswordHash);
    }

    /// <summary>Parola türetmesinden oturum damgası üretir; ham özet çereze yazılmaz.</summary>
    private static string ComputeSessionStamp(string passwordHash) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));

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
