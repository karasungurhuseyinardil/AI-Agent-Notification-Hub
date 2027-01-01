using AiTaskNotifier.Application.Contracts.Devices;
using FluentValidation;

namespace AiTaskNotifier.Application.Validation;

/// <summary>Cihaz kayıt isteğini doğrular.</summary>
public sealed class RegisterDeviceRequestValidator : AbstractValidator<RegisterDeviceRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public RegisterDeviceRequestValidator()
    {
        RuleFor(request => request.Token)
            .NotEmpty().WithMessage("Cihaz belirteci zorunludur.")
            .MaximumLength(3000);

        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Cihaz adı zorunludur.")
            .MaximumLength(200);

        RuleFor(request => request.Platform)
            .Must(value => value is null or "android" or "ios")
            .WithMessage("Platform 'android' ya da 'ios' olmalıdır.");
    }
}
