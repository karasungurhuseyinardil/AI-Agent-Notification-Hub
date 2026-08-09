namespace AiTaskNotifier.Application.Abstractions.Security;

/// <summary>
/// API anahtarı üretimi ve hash'lenmesi.
/// </summary>
public interface IApiKeyHasher
{
    /// <summary>Kriptografik olarak güvenli yeni bir ham anahtar üretir.</summary>
    /// <returns>"atn_" önekli ham anahtar. Yalnızca bir kez gösterilir.</returns>
    string GenerateKey();

    /// <summary>Ham anahtarın saklanacak hash'ini üretir.</summary>
    /// <param name="rawKey">Ham anahtar.</param>
    string Hash(string rawKey);
}
