namespace AiTaskNotifier.Application.Abstractions.Security;

/// <summary>
/// İsteği yapan taraf hakkında denetim kaydı için gereken bilgiler.
/// API katmanında <c>HttpContext</c> üzerinden doldurulur.
/// </summary>
public interface ICurrentActor
{
    /// <summary>
    /// İsteğin ait olduğu kullanıcı. Panel oturumunda giriş yapan kişi, API anahtarıyla
    /// gelen isteklerde anahtarın sahibi. Kullanıcı tanımlanmamış kurulumda ve arka plan
    /// servislerinde <see langword="null"/> olur; veri yalıtımı bu değere dayanır.
    /// </summary>
    Guid? UserId { get; }

    /// <summary>İsteği yapan API anahtarının kimliği.</summary>
    Guid? ApiKeyId { get; }

    /// <summary>İsteği yapan API anahtarının adı.</summary>
    string? ApiKeyName { get; }

    /// <summary>İsteğin geldiği IP adresi.</summary>
    string? IpAddress { get; }
}
