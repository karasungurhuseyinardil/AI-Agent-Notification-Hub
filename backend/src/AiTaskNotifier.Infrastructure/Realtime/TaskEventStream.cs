using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using AiTaskNotifier.Application.Abstractions.Realtime;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Infrastructure.Realtime;

/// <summary>
/// <see cref="ITaskEventStream"/>'in bellek içi uygulaması. Her dinleyici kendi sınırlı
/// kanalını alır.
/// </summary>
/// <remarks>
/// Kanal sınırlıdır ve dolduğunda en eski olay düşer. Sınırsız kuyruk, sekmesi arka planda
/// donmuş tek bir tarayıcının süreci belleğe boğması demekti; olay kaybı ise yalnızca bir
/// tazeleme gecikmesi çünkü panel kopuşta listeyi zaten baştan okuyor.
/// <para>
/// Tek süreç kapsar. Birden fazla örnek çalıştıran bir kurulumda her örnek yalnızca kendi
/// isteklerini duyurur; ölçeklenirse araya bir dağıtım katmanı (Redis vb.) girmesi gerekir.
/// </para>
/// </remarks>
public sealed class TaskEventStream : ITaskEventStream
{
    /// <summary>Dinleyici başına tutulacak en fazla olay.</summary>
    private const int SubscriberQueueCapacity = 64;

    private readonly ConcurrentDictionary<Guid, Subscriber> _subscribers = new();
    private readonly ILogger<TaskEventStream> _logger;

    /// <summary>Yeni bir <see cref="TaskEventStream"/> oluşturur.</summary>
    /// <param name="logger">Günlükçü.</param>
    public TaskEventStream(ILogger<TaskEventStream> logger) => _logger = logger;

    /// <inheritdoc />
    public void Publish(TaskEvent taskEvent)
    {
        ArgumentNullException.ThrowIfNull(taskEvent);

        foreach (var subscriber in _subscribers.Values)
        {
            // Yalıtım burada: bir kullanıcının görev başlığı başka kullanıcının açık
            // sekmesine düşmemeli. Sahipsiz kayıt (kullanıcısız kurulum) yalnızca sahipsiz
            // dinleyiciye gider.
            if (subscriber.OwnerUserId != taskEvent.OwnerUserId)
            {
                continue;
            }

            subscriber.Channel.Writer.TryWrite(taskEvent);
        }
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<TaskEvent> SubscribeAsync(
        Guid? ownerUserId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();

        var channel = Channel.CreateBounded<TaskEvent>(new BoundedChannelOptions(SubscriberQueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
        });

        _subscribers[id] = new Subscriber(ownerUserId, channel);
        _logger.LogDebug("Canlı akış dinleyicisi eklendi. Toplam: {Count}.", _subscribers.Count);

        try
        {
            await foreach (var taskEvent in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                yield return taskEvent;
            }
        }
        finally
        {
            _subscribers.TryRemove(id, out _);
            _logger.LogDebug("Canlı akış dinleyicisi ayrıldı. Kalan: {Count}.", _subscribers.Count);
        }
    }

    private sealed record Subscriber(Guid? OwnerUserId, Channel<TaskEvent> Channel);
}
