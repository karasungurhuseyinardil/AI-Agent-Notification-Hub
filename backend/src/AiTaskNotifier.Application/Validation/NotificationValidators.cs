using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Contracts.ApiKeys;
using AiTaskNotifier.Application.Contracts.Notifications;
using FluentValidation;

namespace AiTaskNotifier.Application.Validation;

/// <summary>Serbest bildirim gönderme isteğini doğrular.</summary>
public sealed class SendNotificationRequestValidator : AbstractValidator<SendNotificationRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public SendNotificationRequestValidator()
    {
        RuleFor(request => request.Title)
            .NotEmpty().WithMessage("Başlık zorunludur.")
            .MaximumLength(300);

        RuleFor(request => request.Body)
            .NotEmpty().WithMessage("Gövde zorunludur.")
            .MaximumLength(4000);

        RuleFor(request => request.ClickUrl)
            .MaximumLength(1000)
            .Must(BeAbsoluteUrl)
            .When(request => !string.IsNullOrWhiteSpace(request.ClickUrl))
            .WithMessage("ClickUrl mutlak bir adres olmalıdır.");

        RuleFor(request => request.Tags)
            .Must(tags => tags is null || string.Join(',', tags).Length <= 500)
            .WithMessage("Etiketlerin toplam uzunluğu 500 karakteri aşamaz.");
    }

    private static bool BeAbsoluteUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}

/// <summary>Kanal yapılandırma isteğini doğrular.</summary>
public sealed class SaveNotificationChannelRequestValidator : AbstractValidator<SaveNotificationChannelRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public SaveNotificationChannelRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Kanal adı zorunludur.")
            .MaximumLength(200);

        RuleFor(request => request.Channel).IsInEnum();

        RuleFor(request => request.Settings)
            .Must(settings => settings is null || (JsonDictionary.Serialize(settings)?.Length ?? 0) <= 4000)
            .WithMessage("Kanal ayarları 4000 karakteri aşamaz.");
    }
}

/// <summary>Sağlayıcı test isteğini doğrular.</summary>
public sealed class TestProviderRequestValidator : AbstractValidator<TestProviderRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public TestProviderRequestValidator()
    {
        RuleFor(request => request.Channel).IsInEnum();
        RuleFor(request => request.Message).MaximumLength(1000);
    }
}

/// <summary>API anahtarı oluşturma isteğini doğrular.</summary>
public sealed class CreateApiKeyRequestValidator : AbstractValidator<CreateApiKeyRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public CreateApiKeyRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Anahtar adı zorunludur.")
            .MaximumLength(200);

        RuleFor(request => request.ExpiresAt)
            .Must(value => value is null || value > DateTimeOffset.UtcNow)
            .WithMessage("Geçerlilik bitişi gelecekte olmalıdır.");
    }
}
