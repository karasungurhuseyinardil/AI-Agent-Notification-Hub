using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Application.Contracts.Users;
using AiTaskNotifier.Application.Mapping;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Application.Features.Users;

/// <summary>
/// <see cref="IUserService"/> uygulaması.
/// </summary>
public sealed class UserService : IUserService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwords;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditRecorder _audit;
    private readonly ILogger<UserService> _logger;

    /// <summary>Yeni bir <see cref="UserService"/> oluşturur.</summary>
    /// <param name="users">Kullanıcı deposu.</param>
    /// <param name="passwords">Parola türetici.</param>
    /// <param name="unitOfWork">İş birimi.</param>
    /// <param name="audit">Denetim kaydedici.</param>
    /// <param name="logger">Günlükçü.</param>
    public UserService(
        IUserRepository users,
        IPasswordHasher passwords,
        IUnitOfWork unitOfWork,
        IAuditRecorder audit,
        ILogger<UserService> logger)
    {
        _users = users;
        _passwords = passwords;
        _unitOfWork = unitOfWork;
        _audit = audit;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        var users = await _users.ListAsync(cancellationToken).ConfigureAwait(false);
        return [.. users.OrderBy(user => user.Email, StringComparer.Ordinal).Select(user => user.ToResponse())];
    }

    /// <inheritdoc />
    public async Task<UserResponse> CreateAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = User.Normalize(request.Email);

        var existing = await _users.GetByEmailAsync(email, cancellationToken).ConfigureAwait(false);

        if (existing is not null)
        {
            throw new BadRequestException("Bu e-posta ile bir kullanıcı zaten var.");
        }

        var user = new User
        {
            Email = email,
            PasswordHash = _passwords.Hash(request.Password),
            DisplayName = ResolveDisplayName(request.DisplayName, email),
            Role = request.Role ?? UserRole.Member,
        };

        await _users.AddAsync(user, cancellationToken).ConfigureAwait(false);

        await _audit
            .RecordAsync("User.Create", nameof(User), user.Id, email, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogWarning("Kullanıcı oluşturuldu: {Email} ({Role}).", email, user.Role);

        return user.ToResponse();
    }

    /// <inheritdoc />
    public async Task<UserResponse> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        Guid actingUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await _users.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                   ?? throw new NotFoundException("Kullanıcı", id);

        // Yönetici kendi erişimini elinden alamaz. Aksi hâlde tek yöneticili bir kurulumda
        // yanlış bir tıklama panelin kullanıcı yönetimini kalıcı olarak kilitler; geri
        // dönüş yalnızca veritabanına elle müdahaleyle mümkün olurdu.
        if (id == actingUserId)
        {
            if (request.IsActive == false)
            {
                throw new BadRequestException("Kendi hesabınızı pasife alamazsınız.");
            }

            if (request.Role is { } newRole && newRole != user.Role && user.Role == UserRole.Admin)
            {
                throw new BadRequestException("Kendi yönetici rolünüzü kaldıramazsınız.");
            }
        }

        if (request.DisplayName is { } displayName && !string.IsNullOrWhiteSpace(displayName))
        {
            user.DisplayName = displayName.Trim();
        }

        user.Role = request.Role ?? user.Role;

        if (request.IsActive is { } isActive)
        {
            user.IsActive = isActive;

            // Yeniden etkinleştirilen hesap kilitli kalmasın: kilit, hatalı parola
            // denemelerinin sayacıdır ve yöneticinin kararını geçersiz kılmamalı.
            if (isActive)
            {
                user.LockedUntil = null;
                user.FailedLoginCount = 0;
            }
        }

        _users.Update(user);

        await _audit
            .RecordAsync("User.Update", nameof(User), user.Id, user.Email, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogWarning(
            "Kullanıcı güncellendi: {Email} (rol {Role}, etkin {IsActive}).",
            user.Email,
            user.Role,
            user.IsActive);

        return user.ToResponse();
    }

    /// <inheritdoc />
    public async Task ResetPasswordAsync(
        Guid id,
        ResetUserPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await _users.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                   ?? throw new NotFoundException("Kullanıcı", id);

        user.PasswordHash = _passwords.Hash(request.NewPassword);
        user.FailedLoginCount = 0;
        user.LockedUntil = null;

        _users.Update(user);

        await _audit
            .RecordAsync("User.ResetPassword", nameof(User), user.Id, user.Email, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogWarning("Kullanıcı parolası yönetici tarafından sıfırlandı: {Email}.", user.Email);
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
}
