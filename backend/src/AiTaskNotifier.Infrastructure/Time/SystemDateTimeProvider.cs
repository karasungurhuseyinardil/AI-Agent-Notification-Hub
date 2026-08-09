using AiTaskNotifier.Application.Abstractions.Time;

namespace AiTaskNotifier.Infrastructure.Time;

/// <summary>
/// Sistem saatini kullanan <see cref="IDateTimeProvider"/>. Her zaman UTC döner.
/// </summary>
public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    /// <inheritdoc />
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
