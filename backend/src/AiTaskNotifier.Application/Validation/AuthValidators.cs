using AiTaskNotifier.Application.Contracts.Auth;
using FluentValidation;

namespace AiTaskNotifier.Application.Validation;

/// <summary>Giriş isteğini doğrular.</summary>
public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public LoginRequestValidator()
    {
        // Burada yalnızca alanların dolu olduğuna bakılır. Parola politikası
        // doğrulanmaz: yanlış parola ile "parola en az 12 karakter olmalı" cevabı vermek,
        // saldırgana kayıtlı parolanın biçimi hakkında bilgi verirdi.
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("E-posta zorunludur.")
            .MaximumLength(320);

        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("Parola zorunludur.")
            .MaximumLength(200);
    }
}

/// <summary>Kayıt isteğini doğrular.</summary>
public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public RegisterRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("E-posta zorunludur.")
            .MaximumLength(320)
            .EmailAddress().WithMessage("Geçerli bir e-posta adresi girin.");

        // Girişin aksine burada parola politikası söylenebilir: değeri kullanıcı yeni
        // belirliyor, bir tahmine geri bildirim verilmiyor.
        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("Parola zorunludur.")
            .MinimumLength(ChangePasswordRequestValidator.MinimumPasswordLength)
            .WithMessage($"Parola en az {ChangePasswordRequestValidator.MinimumPasswordLength} karakter olmalıdır.")
            .MaximumLength(200);

        RuleFor(request => request.DisplayName)
            .MaximumLength(200);
    }
}

/// <summary>Sıfırlama bağlantısı isteğini doğrular.</summary>
public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public ForgotPasswordRequestValidator() =>
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("E-posta zorunludur.")
            .MaximumLength(320);
}

/// <summary>Belirteçle parola sıfırlama isteğini doğrular.</summary>
public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    /// <summary>Kuralları tanımlar.</summary>
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.Token)
            .NotEmpty().WithMessage("Sıfırlama belirteci zorunludur.")
            .MaximumLength(200);

        RuleFor(request => request.NewPassword)
            .NotEmpty().WithMessage("Yeni parola zorunludur.")
            .MinimumLength(ChangePasswordRequestValidator.MinimumPasswordLength)
            .WithMessage($"Yeni parola en az {ChangePasswordRequestValidator.MinimumPasswordLength} karakter olmalıdır.")
            .MaximumLength(200);
    }
}

/// <summary>Parola değiştirme isteğini doğrular.</summary>
public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    /// <summary>Parolanın en az bu kadar karakter olması gerekir.</summary>
    public const int MinimumPasswordLength = 12;

    /// <summary>Kuralları tanımlar.</summary>
    public ChangePasswordRequestValidator()
    {
        RuleFor(request => request.CurrentPassword)
            .NotEmpty().WithMessage("Mevcut parola zorunludur.");

        RuleFor(request => request.NewPassword)
            .NotEmpty().WithMessage("Yeni parola zorunludur.")
            .MinimumLength(MinimumPasswordLength)
            .WithMessage($"Yeni parola en az {MinimumPasswordLength} karakter olmalıdır.")
            .MaximumLength(200)
            .NotEqual(request => request.CurrentPassword)
            .WithMessage("Yeni parola mevcut paroladan farklı olmalıdır.");
    }
}
