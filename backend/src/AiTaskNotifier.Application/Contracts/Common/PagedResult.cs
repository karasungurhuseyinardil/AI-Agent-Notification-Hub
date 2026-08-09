namespace AiTaskNotifier.Application.Contracts.Common;

/// <summary>
/// Sayfalı sorgu sonucu.
/// </summary>
/// <typeparam name="T">Öğe türü.</typeparam>
/// <param name="Items">Bu sayfadaki öğeler.</param>
/// <param name="Page">1 tabanlı sayfa numarası.</param>
/// <param name="PageSize">Sayfa başına öğe sayısı.</param>
/// <param name="TotalCount">Filtreye uyan toplam öğe sayısı.</param>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    /// <summary>Toplam sayfa sayısı.</summary>
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    /// <summary>Sonraki sayfa var mı.</summary>
    public bool HasNextPage => Page < TotalPages;

    /// <summary>Önceki sayfa var mı.</summary>
    public bool HasPreviousPage => Page > 1;

    /// <summary>Öğeleri dönüştürerek sayfalama bilgisini korur.</summary>
    /// <typeparam name="TResult">Hedef öğe türü.</typeparam>
    /// <param name="selector">Dönüştürücü.</param>
    public PagedResult<TResult> Map<TResult>(Func<T, TResult> selector) =>
        new([.. Items.Select(selector)], Page, PageSize, TotalCount);
}
