using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Validation;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Api.Setup;

/// <summary>
/// <c>--reset-password &lt;e-posta&gt;</c>: parolasını unutan kullanıcıyı sunucunun başındaki
/// kişi kurtarır.
/// </summary>
/// <remarks>
/// E-posta ayarlanmamış kurulumda tek yönetici parolasını unutursa panelden çıkış yolu
/// kalmıyordu. Komut ağdan erişilemez; veritabanı dosyasını zaten açabilen kişi çalıştırır.
/// </remarks>
public static class PasswordResetCommand
{
    /// <summary>Komut satırı anahtarı.</summary>
    public const string Argument = "--reset-password";

    /// <summary>Uygulama bu komut için mi çalıştırıldı.</summary>
    public static bool IsRequested(string[] args) =>
        args is [Argument, ..];

    /// <summary>Yeni parolayı sorar ve kaydeder.</summary>
    /// <returns>Süreç çıkış kodu; <c>0</c> başarı.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services,
        string? email,
        Func<string, string?> askPassword,
        TextWriter output,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(askPassword);
        ArgumentNullException.ThrowIfNull(output);

        if (string.IsNullOrWhiteSpace(email))
        {
            await output.WriteLineAsync($"Kullanım: {Argument} <e-posta>");
            return 2;
        }

        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var user = await users.GetByEmailAsync(User.Normalize(email), cancellationToken);

        if (user is null)
        {
            await output.WriteLineAsync("Bu e-postayla kayıtlı kullanıcı yok. Parola değişmedi.");
            return 1;
        }

        var password = askPassword("Yeni parola: ");

        if (password is null || password.Length < ChangePasswordRequestValidator.MinimumPasswordLength)
        {
            await output.WriteLineAsync(
                $"Parola en az {ChangePasswordRequestValidator.MinimumPasswordLength} karakter olmalı. Parola değişmedi.");
            return 1;
        }

        if (!string.Equals(password, askPassword("Yeni parola (tekrar): "), StringComparison.Ordinal))
        {
            await output.WriteLineAsync("Parolalar aynı değil. Parola değişmedi.");
            return 1;
        }

        user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(password);
        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        users.Update(user);

        await scope.ServiceProvider.GetRequiredService<IAuditRecorder>()
            .RecordAsync("User.ResetPassword", nameof(User), user.Id, "Komut satırından", cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken);

        await output.WriteLineAsync("Parola değişti. Yeni parolayla giriş yapabilirsiniz.");
        return 0;
    }

    /// <summary>Parolayı ekrana yazmadan okur; girdi yönlendirilmişse satır okur.</summary>
    public static string? AskOnConsole(string prompt)
    {
        Console.Write(prompt);

        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }

        var typed = new System.Text.StringBuilder();

        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                typed.Length = Math.Max(0, typed.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                typed.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return typed.ToString();
    }
}
