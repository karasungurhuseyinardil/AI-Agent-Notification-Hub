namespace AiTaskNotifier.Application.Common;

/// <summary>Mobil cihaz kanalının ayar anahtarları.</summary>
public static class DeviceSettings
{
    /// <summary>Telefonun Firebase kurulum kimliği (FID). Anahtar adı "token" içerdiği için API yanıtlarında maskelenir.</summary>
    public const string Token = "token";

    /// <summary>Cihazın platformu.</summary>
    public const string Platform = "platform";
}
