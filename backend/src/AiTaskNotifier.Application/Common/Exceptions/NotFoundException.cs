namespace AiTaskNotifier.Application.Common.Exceptions;

/// <summary>
/// İstenen kaynağın bulunamadığını bildirir. API katmanında HTTP 404'e çevrilir.
/// </summary>
public sealed class NotFoundException : Exception
{
    /// <summary>Yeni bir <see cref="NotFoundException"/> oluşturur.</summary>
    /// <param name="resource">Kaynak türü (ör. "Görev").</param>
    /// <param name="key">Aranan anahtar.</param>
    public NotFoundException(string resource, object key)
        : base($"{resource} bulunamadı: {key}")
    {
        Resource = resource;
        Key = key;
    }

    /// <summary>Kaynak türü.</summary>
    public string Resource { get; }

    /// <summary>Aranan anahtar.</summary>
    public object Key { get; }
}
