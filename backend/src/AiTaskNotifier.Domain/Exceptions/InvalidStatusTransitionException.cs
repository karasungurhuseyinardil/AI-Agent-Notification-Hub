using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Domain.Exceptions;

/// <summary>
/// Durum makinesinin izin vermediği bir geçiş denendiğinde fırlatılır.
/// </summary>
public sealed class InvalidStatusTransitionException : DomainException
{
    /// <summary>Yeni bir <see cref="InvalidStatusTransitionException"/> oluşturur.</summary>
    /// <param name="from">Mevcut durum.</param>
    /// <param name="to">Hedeflenen durum.</param>
    public InvalidStatusTransitionException(TaskRunStatus from, TaskRunStatus to)
        : base($"'{from}' durumundan '{to}' durumuna geçiş yapılamaz.")
    {
        From = from;
        To = to;
    }

    /// <summary>Geçişin başlangıç durumu.</summary>
    public TaskRunStatus From { get; }

    /// <summary>Geçişin hedef durumu.</summary>
    public TaskRunStatus To { get; }
}
