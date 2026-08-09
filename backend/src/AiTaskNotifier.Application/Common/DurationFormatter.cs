namespace AiTaskNotifier.Application.Common;

/// <summary>
/// Süreleri bildirim metnine uygun kısa Türkçe biçime çevirir.
/// </summary>
public static class DurationFormatter
{
    /// <summary>Milisaniyeyi "18 dakika", "2 sa 5 dk", "12 saniye" gibi metne çevirir.</summary>
    /// <param name="milliseconds">Süre (milisaniye).</param>
    public static string Humanize(long milliseconds)
    {
        if (milliseconds < 0)
        {
            milliseconds = 0;
        }

        var span = TimeSpan.FromMilliseconds(milliseconds);

        if (span.TotalSeconds < 1)
        {
            return $"{milliseconds} ms";
        }

        if (span.TotalMinutes < 1)
        {
            return $"{(int)span.TotalSeconds} saniye";
        }

        if (span.TotalHours < 1)
        {
            var seconds = span.Seconds;
            return seconds == 0
                ? $"{(int)span.TotalMinutes} dakika"
                : $"{(int)span.TotalMinutes} dk {seconds} sn";
        }

        var minutes = span.Minutes;
        return minutes == 0
            ? $"{(int)span.TotalHours} saat"
            : $"{(int)span.TotalHours} sa {minutes} dk";
    }
}
