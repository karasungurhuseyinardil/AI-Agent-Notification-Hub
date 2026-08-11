using AiTaskNotifier.Application.Contracts.Users;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Mapping;

/// <summary>
/// Kullanıcıları dış temsile çevirir. Parola türetmesi hiçbir yanıta girmez.
/// </summary>
public static class UserMappings
{
    /// <summary>Kullanıcıyı yönetim ekranı temsiline çevirir.</summary>
    /// <param name="user">Kaynak kullanıcı.</param>
    public static UserResponse ToResponse(this User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return new UserResponse(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Role,
            user.IsActive,
            user.LastLoginAt,
            user.LockedUntil,
            user.CreatedAt);
    }
}
