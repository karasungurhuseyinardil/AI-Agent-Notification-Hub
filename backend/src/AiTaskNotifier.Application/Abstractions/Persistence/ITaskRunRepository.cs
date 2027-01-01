using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Abstractions.Persistence;

/// <summary>
/// Görev kayıtlarına özgü sorgular.
/// </summary>
public interface ITaskRunRepository : IRepository<TaskRun>
{
    /// <summary>Görevi durum geçmişi ile birlikte getirir.</summary>
    /// <param name="id">Görev kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRun?> GetWithHistoryAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Çağıranın verdiği dış kimliğe göre görev arar (idempotency).</summary>
    /// <param name="externalId">Dış kimlik.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRun?> GetByExternalIdAsync(string externalId, CancellationToken cancellationToken = default);

    /// <summary>Filtreli ve sayfalı görev listesi döner.</summary>
    /// <param name="query">Filtre ve sayfalama parametreleri.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<PagedResult<TaskRun>> QueryAsync(TaskRunQueryParameters query, CancellationToken cancellationToken = default);

    /// <summary>En son başlayan görevleri döner.</summary>
    /// <param name="count">Getirilecek kayıt sayısı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<TaskRun>> GetRecentAsync(int count, CancellationToken cancellationToken = default);

    /// <summary>Dashboard için toplu sayaçları tek turda hesaplar.</summary>
    /// <param name="todayStartUtc">"Bugün" penceresinin UTC başlangıcı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRunStatistics> GetStatisticsAsync(DateTimeOffset todayStartUtc, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verilen andan bugüne kadar başlamış görevlerin token toplamlarını döner.
    /// Pencere <see cref="TaskRun.StartedAt"/> üzerinden seçilir: bir görevin tüketimi
    /// başladığı güne yazılır, gece yarısını aşan görev iki güne bölünmez.
    /// </summary>
    /// <param name="fromUtc">Pencerenin UTC başlangıcı (dâhil).</param>
    /// <param name="excludeTaskId">
    /// Toplamdan çıkarılacak görev. Bildirim metni görev daha kaydedilmeden üretildiği için
    /// çağıran o görevin tüketimini kendisi ekler; burada dışlanmazsa kayıt sırasına göre
    /// bazen sayılır bazen sayılmaz olurdu.
    /// </param>
    /// <param name="ownerUserId">
    /// <paramref name="filterByOwner"/> etkinse toplamın sınırlandığı kullanıcı kimliği.
    /// Arka plan servislerinde geçerli aktör olmadığı için açıkça geçilir.
    /// </param>
    /// <param name="filterByOwner">
    /// <see langword="true"/> ise genel sahip filtresi yerine <paramref name="ownerUserId"/>
    /// kullanılır.
    /// </param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TokenUsageTotals> GetTokenUsageAsync(
        DateTimeOffset fromUtc,
        Guid? excludeTaskId = null,
        Guid? ownerUserId = null,
        bool filterByOwner = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aynı pencereyi model başına kırar. Maliyet her modelde farklı fiyatlandığı için
    /// tek toplamdan hesaplanamaz.
    /// </summary>
    /// <param name="fromUtc">Pencerenin başlangıcı.</param>
    /// <param name="excludeTaskId">Toplamdan çıkarılacak görev; henüz kaydedilmemiş görev için.</param>
    /// <param name="ownerUserId">
    /// <paramref name="filterByOwner"/> etkinse toplamın sınırlandığı kullanıcı kimliği.
    /// </param>
    /// <param name="filterByOwner">
    /// <see langword="true"/> ise genel sahip filtresi yerine <paramref name="ownerUserId"/>
    /// kullanılır.
    /// </param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<ModelTokenUsage>> GetTokenUsageByModelAsync(
        DateTimeOffset fromUtc,
        Guid? excludeTaskId = null,
        Guid? ownerUserId = null,
        bool filterByOwner = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Analitik penceresindeki görevleri dört alanla döner: başlangıç, durum, süre, hata.
    /// Kovalama ve sınıflandırma uygulama katmanında yapılır — gün gruplaması ve metin
    /// normalleştirmesi sağlayıcıya göre değişen SQL üretir, iki veritabanında farklı
    /// sonuç veren bir rapor ise rapor değildir.
    /// </summary>
    /// <param name="fromUtc">Pencerenin UTC başlangıcı (dâhil).</param>
    /// <param name="maxSamples">
    /// Okunacak en fazla kayıt. Pencere çok yoğunsa en yeniler alınır; tavan olmadan
    /// tek istek yüz binlerce satırı belleğe çekebilirdi.
    /// </param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<TaskOutcomeSample>> GetOutcomeSamplesAsync(
        DateTimeOffset fromUtc,
        int maxSamples,
        CancellationToken cancellationToken = default);

    /// <summary>Tamamlanmış görevler içinde en uzun süreni döner.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRun?> GetLongestAsync(CancellationToken cancellationToken = default);

    /// <summary>En son başarısız olan görevi döner.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRun?> GetLatestFailureAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Bitmemiş (çalışan, bekleyen ve başlamamış) görevleri durum geçmişiyle birlikte,
    /// izlenir hâlde döner. Zaman aşımı gözcüsü her tur bunu okur; her görevin kendi
    /// toleransı olabildiği için eşik filtresi bellekte uygulanır (sayıları küçüktür).
    /// </summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<TaskRun>> GetUnfinishedAsync(CancellationToken cancellationToken = default);

    /// <summary>Göreve ait log satırlarını kronolojik döner.</summary>
    /// <param name="taskRunId">Görev kimliği.</param>
    /// <param name="limit">En fazla kaç satır döneceği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<TaskLog>> GetLogsAsync(Guid taskRunId, int limit, CancellationToken cancellationToken = default);

    /// <summary>Göreve ait durum geçmişini kronolojik döner.</summary>
    /// <param name="taskRunId">Görev kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<TaskStatusHistory>> GetHistoryAsync(Guid taskRunId, CancellationToken cancellationToken = default);

    /// <summary>Log satırı ekler.</summary>
    /// <param name="log">Eklenecek log.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task AddLogAsync(TaskLog log, CancellationToken cancellationToken = default);

    /// <summary>
    /// Durum geçiş kaydı ekler.
    /// <para>
    /// Kimlikler istemci tarafında üretildiği için EF, yalnızca koleksiyona eklenmiş bir alt
    /// kaydı "var olan satır" sanıp <c>UPDATE</c> dener. Bu yüzden geçiş kayıtları bağlama
    /// açıkça eklenir.
    /// </para>
    /// </summary>
    /// <param name="history">Eklenecek geçiş kaydı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task AddStatusHistoryAsync(TaskStatusHistory history, CancellationToken cancellationToken = default);
}
