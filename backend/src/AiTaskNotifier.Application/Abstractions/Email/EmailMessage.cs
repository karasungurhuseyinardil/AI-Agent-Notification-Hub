namespace AiTaskNotifier.Application.Abstractions.Email;

/// <summary>Gönderilecek e-posta.</summary>
/// <param name="ToAddress">Alıcı adresi.</param>
/// <param name="Subject">Konu.</param>
/// <param name="TextBody">Düz metin gövde.</param>
/// <param name="HtmlBody">HTML gövde; verilmezse yalnızca düz metin gönderilir.</param>
public sealed record EmailMessage(
    string ToAddress,
    string Subject,
    string TextBody,
    string? HtmlBody = null);
