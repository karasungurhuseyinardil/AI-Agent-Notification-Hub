namespace AiTaskNotifier.Application.Abstractions.Notifications;

/// <summary>
/// Bildirimden panele dönen bağlantıları üretir.
/// </summary>
/// <remarks>
/// Panelin dış adresi yapılandırmadan gelir, isteğin <c>Host</c> başlığından değil: bildirim
/// arka planda da üretiliyor (zaman aşımı gözcüsü, dağıtıcı) ve orada hiçbir istek yok.
/// Adres tanımlı değilse bağlantı üretilmez — yanlış bir adrese götüren bildirim, bağlantısız
/// bildirimden kötüdür.
/// </remarks>
public interface IPanelLinkProvider
{
    /// <summary>Görev ayrıntı sayfasının tam adresi; panel adresi tanımlı değilse <see langword="null"/>.</summary>
    /// <param name="taskRunId">Görev kimliği.</param>
    string? TaskUrl(Guid taskRunId);
}
