using AiTaskNotifier.Application.Contracts.Users;
using FluentValidation;

namespace AiTaskNotifier.Application.Validation;

/// <summary>Yeni kullanıcı isteğini doğrular.</summary>
public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public CreateUserRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("E-posta zorunludur.")
            .MaximumLength(320)
            .EmailAddress().WithMessage("Geçerli bir e-posta adresi girin.");

        // Parola politikası burada uygulanabilir: değeri yöneticinin kendisi belirliyor,
        // giriş denemesi değil — uzunluk kuralını söylemek kimseye bilgi sızdırmaz.
        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("Parola zorunludur.")
            .MinimumLength(ChangePasswordRequestValidator.MinimumPasswordLength)
            .WithMessage($"Parola en az {ChangePasswordRequestValidator.MinimumPasswordLength} karakter olmalıdır.")
            .MaximumLength(200);

        RuleFor(request => request.DisplayName)
            .MaximumLength(200);
    }
}

/// <summary>Kullanıcı güncelleme isteğini doğrular.</summary>
public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public UpdateUserRequestValidator() =>
        RuleFor(request => request.DisplayName)
            .MaximumLength(200);
}

/// <summary>Yönetici parola sıfırlama isteğini doğrular.</summary>
public sealed class ResetUserPasswordRequestValidator : AbstractValidator<ResetUserPasswordRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public ResetUserPasswordRequestValidator() =>
        RuleFor(request => request.NewPassword)
            .NotEmpty().WithMessage("Yeni parola zorunludur.")
            .MinimumLength(ChangePasswordRequestValidator.MinimumPasswordLength)
            .WithMessage($"Yeni parola en az {ChangePasswordRequestValidator.MinimumPasswordLength} karakter olmalıdır.")
            .MaximumLength(200);
}
