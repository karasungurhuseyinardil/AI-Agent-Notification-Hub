using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Tasks;

namespace AiTaskNotifier.Application.Features.TaskRuns;

/// <summary>
/// Görev yaşam döngüsü kullanım senaryoları. API katmanı bu arayüzün ötesinde iş kuralı bilmez.
/// </summary>
public interface ITaskRunService
{
    /// <summary>Yeni görev açar. <c>ExternalId</c> verilmişse idempotenttir.</summary>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRunDetailResponse> CreateAsync(CreateTaskRunRequest request, CancellationToken cancellationToken = default);

    /// <summary>Görevin bağlam ve sayaç alanlarını günceller.</summary>
    /// <param name="id">Görev kimliği.</param>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRunDetailResponse> UpdateAsync(Guid id, UpdateTaskRunRequest request, CancellationToken cancellationToken = default);

    /// <summary>Görevin durumunu değiştirir ve gerekiyorsa bildirim kuyruğa alır.</summary>
    /// <param name="id">Görev kimliği.</param>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRunDetailResponse> UpdateStatusAsync(Guid id, UpdateTaskStatusRequest request, CancellationToken cancellationToken = default);

    /// <summary>Görevi başarı veya hata ile sonlandırır.</summary>
    /// <param name="id">Görev kimliği.</param>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRunDetailResponse> CompleteAsync(Guid id, CompleteTaskRunRequest request, CancellationToken cancellationToken = default);

    /// <summary>Görevi iptal eder.</summary>
    /// <param name="id">Görev kimliği.</param>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRunDetailResponse> CancelAsync(Guid id, CancelTaskRunRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Görevi kalıcı olarak siler. Log ve durum geçmişi birlikte gider; gönderilmiş bildirim
    /// kayıtları geçmişte kalır, yalnızca görev bağlantıları kopar.
    /// </summary>
    /// <param name="id">Görev kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Göreve log satırı ekler ve yaşam sinyalini tazeler.</summary>
    /// <param name="id">Görev kimliği.</param>
    /// <param name="request">İstek.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskLogResponse> AddLogAsync(Guid id, AddTaskLogRequest request, CancellationToken cancellationToken = default);

    /// <summary>Görevin tam ayrıntısını döner.</summary>
    /// <param name="id">Görev kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskRunDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Filtreli ve sayfalı görev listesi döner.</summary>
    /// <param name="query">Filtreler.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<PagedResult<TaskRunSummaryResponse>> QueryAsync(TaskRunQueryParameters query, CancellationToken cancellationToken = default);

    /// <summary>Görevin log satırlarını döner.</summary>
    /// <param name="id">Görev kimliği.</param>
    /// <param name="limit">En fazla kaç satır döneceği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<TaskLogResponse>> GetLogsAsync(Guid id, int limit = 500, CancellationToken cancellationToken = default);
}
