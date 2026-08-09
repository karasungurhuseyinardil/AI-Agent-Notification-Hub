using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Notifications;

namespace AiTaskNotifier.Application.Features.Notifications;

/// <summary>
/// Bildirim gönderimi, geçmişi ve kanal yönetimi kullanım senaryoları.
/// </summary>
public interface INotificationService
{
    /// <summary>Serbest içerikli bildirimi kuyruğa alır.</summary>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationResponse>> SendAsync(
        SendNotificationRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Bildirim geçmişini sayfalı döner.</summary>
    /// <param name="query">Filtreler.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<PagedResult<NotificationResponse>> QueryAsync(
        NotificationQueryParameters query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Kanalı canlı test eder. Kuyruğu atlar, sağlayıcıyı doğrudan çağırır;
    /// yapılandırma hatası anında görünür.
    /// </summary>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TestProviderResponse> TestAsync(TestProviderRequest request, CancellationToken cancellationToken = default);

    /// <summary>Tanımlı kanal yapılandırmalarını döner.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationChannelResponse>> GetChannelsAsync(CancellationToken cancellationToken = default);

    /// <summary>Kanal yapılandırması oluşturur.</summary>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<NotificationChannelResponse> CreateChannelAsync(
        SaveNotificationChannelRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Kanal yapılandırmasını günceller.</summary>
    /// <param name="id">Yapılandırma kimliği.</param>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<NotificationChannelResponse> UpdateChannelAsync(
        Guid id,
        SaveNotificationChannelRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Kanal yapılandırmasını siler.</summary>
    /// <param name="id">Yapılandırma kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task DeleteChannelAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bildirim geçmişinden tek kaydı siler. Henüz gönderilmemiş bir kayıt silinirse
    /// bildirim hiç gönderilmez.
    /// </summary>
    /// <param name="id">Bildirim kaydı kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bildirim geçmişini toptan temizler ve silinen kayıt sayısını döner.
    /// Gönderilmeyi bekleyen kayıtlar korunur; kuyruk boşaltılmaz.
    /// </summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<int> ClearHistoryAsync(CancellationToken cancellationToken = default);
}
