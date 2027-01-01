using AiTaskNotifier.Application.Contracts.Tasks;
using FluentValidation;

namespace AiTaskNotifier.Application.Validation;

/// <summary>Olay zamanının ortak kuralı.</summary>
internal static class OccurredAtRule
{
    /// <summary>Hook kuyruğu olayları en fazla bu kadar saklar.</summary>
    private static readonly TimeSpan MaximumAge = TimeSpan.FromDays(7);

    /// <summary>İstemci saatinin sunucudan ileri olabileceği pay.</summary>
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    public static void MustBeRecent<T>(this IRuleBuilder<T, DateTimeOffset?> rule) =>
        rule.Must(value => value is null
                           || (value <= DateTimeOffset.UtcNow + ClockSkew && value >= DateTimeOffset.UtcNow - MaximumAge))
            .WithMessage("Olay zamanı gelecekte ya da 7 günden eski olamaz.");
}

/// <summary>Yeni görev isteğini doğrular.</summary>
public sealed class CreateTaskRunRequestValidator : AbstractValidator<CreateTaskRunRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public CreateTaskRunRequestValidator()
    {
        RuleFor(request => request.Title)
            .NotEmpty().WithMessage("Başlık zorunludur.")
            .MaximumLength(300);

        RuleFor(request => request.Description).MaximumLength(4000);
        RuleFor(request => request.ExternalId).MaximumLength(200);
        RuleFor(request => request.Project).MaximumLength(200);
        RuleFor(request => request.Branch).MaximumLength(200);
        RuleFor(request => request.CommitSha).MaximumLength(100);
        RuleFor(request => request.MachineName).MaximumLength(200);
        RuleFor(request => request.AgentName).MaximumLength(200);
        RuleFor(request => request.AiModel).MaximumLength(200);
        RuleFor(request => request.PromptName).MaximumLength(200);
        RuleFor(request => request.OccurredAt).MustBeRecent();

        RuleFor(request => request.TimeoutMinutes)
            .InclusiveBetween(0, 10080) // en fazla bir hafta
            .When(request => request.TimeoutMinutes.HasValue)
            .WithMessage("Zaman aşımı 0 (kapalı) ile 10080 dakika arasında olmalıdır.");
    }
}

/// <summary>Görev güncelleme isteğini doğrular.</summary>
public sealed class UpdateTaskRunRequestValidator : AbstractValidator<UpdateTaskRunRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public UpdateTaskRunRequestValidator()
    {
        RuleFor(request => request.Title)
            .NotEmpty().WithMessage("Başlık boş olamaz.")
            .MaximumLength(300)
            .When(request => request.Title is not null);
        RuleFor(request => request.Description).MaximumLength(4000);
        RuleFor(request => request.Project).MaximumLength(200);
        RuleFor(request => request.Branch).MaximumLength(200);
        RuleFor(request => request.CommitSha).MaximumLength(100);
        RuleFor(request => request.ChangedFileCount).GreaterThanOrEqualTo(0).When(r => r.ChangedFileCount.HasValue);
        RuleFor(request => request.TestsPassed).GreaterThanOrEqualTo(0).When(r => r.TestsPassed.HasValue);
        RuleFor(request => request.TestsTotal).GreaterThanOrEqualTo(0).When(r => r.TestsTotal.HasValue);
        RuleFor(request => request.InputTokens).GreaterThanOrEqualTo(0).When(r => r.InputTokens.HasValue);
        RuleFor(request => request.OutputTokens).GreaterThanOrEqualTo(0).When(r => r.OutputTokens.HasValue);
        RuleFor(request => request.CacheCreationTokens).GreaterThanOrEqualTo(0).When(r => r.CacheCreationTokens.HasValue);
        RuleFor(request => request.CacheReadTokens).GreaterThanOrEqualTo(0).When(r => r.CacheReadTokens.HasValue);
        RuleFor(request => request.CostUsd).GreaterThanOrEqualTo(0).When(r => r.CostUsd.HasValue);
        RuleFor(request => request.AiModel).MaximumLength(200);

        RuleFor(request => request.TimeoutMinutes)
            .InclusiveBetween(0, 10080)
            .When(request => request.TimeoutMinutes.HasValue)
            .WithMessage("Zaman aşımı 0 (kapalı) ile 10080 dakika arasında olmalıdır.");
    }
}

/// <summary>Durum güncelleme isteğini doğrular.</summary>
public sealed class UpdateTaskStatusRequestValidator : AbstractValidator<UpdateTaskStatusRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public UpdateTaskStatusRequestValidator()
    {
        RuleFor(request => request.Status)
            .NotEmpty().WithMessage("Durum zorunludur.")
            .MaximumLength(50);

        RuleFor(request => request.Message).MaximumLength(4000);
        RuleFor(request => request.OccurredAt).MustBeRecent();
        RuleFor(request => request.ErrorMessage).MaximumLength(4000);
    }
}

/// <summary>Görev sonlandırma isteğini doğrular.</summary>
public sealed class CompleteTaskRunRequestValidator : AbstractValidator<CompleteTaskRunRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public CompleteTaskRunRequestValidator()
    {
        RuleFor(request => request.Summary).MaximumLength(4000);
        RuleFor(request => request.ErrorMessage).MaximumLength(4000);
        RuleFor(request => request.ErrorFile).MaximumLength(500);
        RuleFor(request => request.OccurredAt).MustBeRecent();
        RuleFor(request => request.ErrorLine).GreaterThan(0).When(r => r.ErrorLine.HasValue);
        RuleFor(request => request.ChangedFileCount).GreaterThanOrEqualTo(0).When(r => r.ChangedFileCount.HasValue);
        RuleFor(request => request.TestsPassed).GreaterThanOrEqualTo(0).When(r => r.TestsPassed.HasValue);
        RuleFor(request => request.TestsTotal).GreaterThanOrEqualTo(0).When(r => r.TestsTotal.HasValue);
        RuleFor(request => request.InputTokens).GreaterThanOrEqualTo(0).When(r => r.InputTokens.HasValue);
        RuleFor(request => request.OutputTokens).GreaterThanOrEqualTo(0).When(r => r.OutputTokens.HasValue);
        RuleFor(request => request.CacheCreationTokens).GreaterThanOrEqualTo(0).When(r => r.CacheCreationTokens.HasValue);
        RuleFor(request => request.CacheReadTokens).GreaterThanOrEqualTo(0).When(r => r.CacheReadTokens.HasValue);
        RuleFor(request => request.CostUsd).GreaterThanOrEqualTo(0).When(r => r.CostUsd.HasValue);
        RuleFor(request => request.AiModel).MaximumLength(200);

        RuleFor(request => request)
            .Must(request => request.TestsPassed is null
                             || request.TestsTotal is null
                             || request.TestsPassed <= request.TestsTotal)
            .WithMessage("Geçen test sayısı toplam test sayısından büyük olamaz.");
    }
}

/// <summary>Görev iptal isteğini doğrular.</summary>
public sealed class CancelTaskRunRequestValidator : AbstractValidator<CancelTaskRunRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public CancelTaskRunRequestValidator() => RuleFor(request => request.Reason).MaximumLength(1000);
}

/// <summary>Log ekleme isteğini doğrular.</summary>
public sealed class AddTaskLogRequestValidator : AbstractValidator<AddTaskLogRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public AddTaskLogRequestValidator()
    {
        RuleFor(request => request.Message)
            .NotEmpty().WithMessage("Log mesajı zorunludur.")
            .MaximumLength(8000);

        RuleFor(request => request.Source).MaximumLength(200);
    }
}
