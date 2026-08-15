using AiTaskNotifier.Application.Contracts.Tasks;

namespace AiTaskNotifier.Application.Abstractions.Realtime;

/// <summary>
/// Görev değişikliklerini panele canlı iletir.
/// </summary>
/// <remarks>
/// Yayın bellek içidir ve tek süreç kapsar. Kalıcı değildir: bağlantısı kopan istemci
/// aradaki olayları kaçırır ve yeniden bağlandığında listeyi baştan okur. Kayıp olay
/// veri kaybı değil, yalnızca bir tazeleme gecikmesi — kalıcı bir olay defteri tutmak,
/// tek kullanıcılı bir panelin ihtiyacının çok ötesinde bir maliyet olurdu.
/// </remarks>
public interface ITaskEventStream
{
    /// <summary>Olayı o an dinleyen herkese duyurur. Dinleyici yoksa hiçbir şey yapmaz.</summary>
    /// <param name="taskEvent">Yayınlanacak olay.</param>
    void Publish(TaskEvent taskEvent);

    /// <summary>
    /// Olayları okumaya başlar. Yalnızca <paramref name="ownerUserId"/> sahibinin
    /// olayları döner — kayıt yalıtımı canlı akışta da geçerlidir.
    /// </summary>
    /// <param name="ownerUserId">Dinleyicinin kullanıcı kimliği; kullanıcısız kurulumda <see langword="null"/>.</param>
    /// <param name="cancellationToken">Bağlantı kapandığında tetiklenir.</param>
    IAsyncEnumerable<TaskEvent> SubscribeAsync(Guid? ownerUserId, CancellationToken cancellationToken);
}

/// <summary>
/// Canlı akışta taşınan tek olay.
/// </summary>
/// <param name="Type">Olay türü: <c>created</c>, <c>updated</c> ya da <c>deleted</c>.</param>
/// <param name="TaskRunId">Görev kimliği.</param>
/// <param name="OwnerUserId">Görevin sahibi; dinleyici filtresi buna bakar.</param>
/// <param name="Task">
/// Görevin son hâli. Silme olayında <see langword="null"/>: silinen kaydın özeti yok,
/// istemcinin ihtiyacı olan tek şey kimliktir.
/// </param>
/// <param name="At">Olayın anı.</param>
public sealed record TaskEvent(
    string Type,
    Guid TaskRunId,
    Guid? OwnerUserId,
    TaskRunSummaryResponse? Task,
    DateTimeOffset At);
