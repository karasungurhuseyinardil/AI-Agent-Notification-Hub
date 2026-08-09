using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Contracts.Tasks;

/// <summary>
/// Görev listesi filtreleri.
/// </summary>
public sealed record TaskRunQueryParameters
{
    /// <summary>Sayfa başına en fazla öğe sayısı.</summary>
    public const int MaxPageSize = 200;

    /// <summary>Duruma göre filtre.</summary>
    public TaskRunStatus? Status { get; init; }

    /// <summary>Türe göre filtre.</summary>
    public TaskKind? Kind { get; init; }

    /// <summary>Projeye göre filtre.</summary>
    public string? Project { get; init; }

    /// <summary>Dala göre filtre.</summary>
    public string? Branch { get; init; }

    /// <summary>Agent'a göre filtre.</summary>
    public string? AgentName { get; init; }

    /// <summary>
    /// Dış kimliğe göre tam eşleşme. Benzersiz olduğu için en çok bir sonuç döner;
    /// bir agent'ın kendi açtığı görevi kimliğini saklamadan bulmasını sağlar.
    /// </summary>
    public string? ExternalId { get; init; }

    /// <summary>Yalnızca aktif (çalışan) görevler.</summary>
    public bool? OnlyActive { get; init; }

    /// <summary>Başlangıç tarihi alt sınırı (dâhil).</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>Başlangıç tarihi üst sınırı (dâhil).</summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>Başlık, açıklama, hata mesajı üzerinde serbest arama.</summary>
    public string? Search { get; init; }

    /// <summary>1 tabanlı sayfa numarası.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Sayfa boyutu.</summary>
    public int PageSize { get; init; } = 25;

    /// <summary>Sınırları güvenli aralığa çeker.</summary>
    public TaskRunQueryParameters Normalized() => this with
    {
        Page = Page < 1 ? 1 : Page,
        PageSize = PageSize < 1 ? 25 : (PageSize > MaxPageSize ? MaxPageSize : PageSize),
    };
}
