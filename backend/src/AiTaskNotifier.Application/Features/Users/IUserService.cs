using AiTaskNotifier.Application.Contracts.Users;

namespace AiTaskNotifier.Application.Features.Users;

/// <summary>
/// Kullanıcı yönetimi kullanım senaryoları. Tümü yönetici yetkisi ister.
/// </summary>
/// <remarks>
/// Hesap silme bilinçli olarak yok: kullanıcı silinseydi ona ait görevler, anahtarlar ve
/// bildirim kanalları ya birlikte silinirdi (geri alınamaz veri kaybı) ya da sahipsiz
/// kalıp hiçbir hesaba görünmezdi. Erişimi kesmek için hesap pasife alınır; pasif
/// hesabın API anahtarları da doğrulamayı geçemez.
/// </remarks>
public interface IUserService
{
    /// <summary>Tüm kullanıcıları döner.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<UserResponse>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Yeni kullanıcı oluşturur.</summary>
    /// <param name="request">Kullanıcı bilgileri.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcıyı günceller.</summary>
    /// <param name="id">Kullanıcı kimliği.</param>
    /// <param name="request">Değişecek alanlar.</param>
    /// <param name="actingUserId">İşlemi yapan yönetici; kendini kilitlemesi engellenir.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<UserResponse> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        Guid actingUserId,
        CancellationToken cancellationToken = default);

    /// <summary>Kullanıcının parolasını sıfırlar ve varsa kilidini kaldırır.</summary>
    /// <param name="id">Kullanıcı kimliği.</param>
    /// <param name="request">Yeni parola.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task ResetPasswordAsync(
        Guid id,
        ResetUserPasswordRequest request,
        CancellationToken cancellationToken = default);
}
