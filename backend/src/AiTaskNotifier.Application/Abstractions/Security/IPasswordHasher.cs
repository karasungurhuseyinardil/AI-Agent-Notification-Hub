namespace AiTaskNotifier.Application.Abstractions.Security;

/// <summary>
/// Parola türetme ve doğrulama.
/// </summary>
public interface IPasswordHasher
{
    /// <summary>Ham parolanın saklanabilir türetmesini üretir.</summary>
    /// <param name="password">Ham parola.</param>
    string Hash(string password);

    /// <summary>Ham parolanın saklanan türetmeyle eşleşip eşleşmediğini söyler.</summary>
    /// <param name="password">Ham parola.</param>
    /// <param name="encodedHash">Saklanan türetme.</param>
    bool Verify(string password, string encodedHash);
}
