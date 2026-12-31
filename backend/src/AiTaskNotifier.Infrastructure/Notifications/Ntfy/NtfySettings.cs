using System.Globalization;
using System.Text.Json;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Infrastructure.Notifications.Ntfy;

/// <summary>
/// Bir ntfy kanalının ayarları. <see cref="Domain.Entities.NotificationChannelConfig.SettingsJson"/>
/// içinden çözülür.
/// </summary>
public sealed class NtfySettings
{
    /// <summary>Varsayılan ntfy sunucusu.</summary>
    public const string DefaultServer = "https://ntfy.sh";

    /// <summary>
    /// <see cref="FlattenPriority"/> ayarının anahtarı. Değer metin olarak saklanır:
    /// <see cref="JsonDictionary"/> sözlüğü <c>string</c> değerlerle çözüyor, sayı yazılırsa
    /// çözümleme patlar ve <em>tüm</em> ayarlar (konu dahil) boşalır.
    /// </summary>
    public const string FlattenPriorityKey = "flattenPriority";

    /// <summary>
    /// Ayar yokken kullanılan düzleştirme seviyesi. Android bildirim gölgesi önce kanal
    /// önemine (importance) göre kova sıralar, saat yalnızca kova içinde işler; ntfy uygulaması
    /// her öncelik için ayrı kanal açtığından farklı önceliklerdeki bildirimler ters kronolojik
    /// sırayı bozar. Varsayılanı <c>Default</c> tutmak listeyi saf zaman sırasına döndürür.
    /// </summary>
    public const NotificationPriority DefaultFlattenPriority = NotificationPriority.Default;

    private static readonly string[] FlattenDisabledValues = ["off", "none", "false", "no", "0"];

    /// <summary>Sunucu adresi.</summary>
    public string Server { get; init; } = DefaultServer;

    /// <summary>Yayın yapılacak konu (topic).</summary>
    public string Topic { get; init; } = string.Empty;

    /// <summary>Erişim jetonu (self-hosted korumalı sunucular için).</summary>
    public string? Token { get; init; }

    /// <summary>Temel kimlik doğrulama kullanıcı adı.</summary>
    public string? Username { get; init; }

    /// <summary>Temel kimlik doğrulama parolası.</summary>
    public string? Password { get; init; }

    /// <summary>
    /// Bu kanaldan çıkan her bildirimin sabitleneceği ntfy önceliği. <see langword="null"/>
    /// ise düzleştirme kapalıdır ve bildirimin kendi önceliği gider — telefonda "bekliyor"
    /// ve hata bildirimleri titrer ama gölgede daha yeni bildirimlerin üstüne çıkar.
    /// Bu değer yalnızca <em>gönderim</em> önceliğidir; kanalın
    /// <see cref="Domain.Entities.NotificationChannelConfig.MinimumPriority"/> eşiği hâlâ
    /// bildirimin gerçek önceliğine bakar, yani düzleştirme filtreyi bozmaz.
    /// </summary>
    public NotificationPriority? FlattenPriority { get; init; } = DefaultFlattenPriority;

    /// <summary>Ayarların gönderim için yeterli olup olmadığını söyler.</summary>
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Topic)
        && Uri.TryCreate(Server, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// JSON ayar metnini çözer. Bilinmeyen anahtarlar yok sayılır,
    /// eksik anahtarlar varsayılana düşer.
    /// </summary>
    /// <param name="settingsJson">Kaynak JSON.</param>
    public static NtfySettings Parse(string? settingsJson)
    {
        var values = JsonDictionary.Deserialize(settingsJson);

        return new NtfySettings
        {
            Server = Get(values, "server") is { Length: > 0 } server ? server.TrimEnd('/') : DefaultServer,
            Topic = Get(values, "topic") ?? string.Empty,
            Token = Get(values, "token"),
            Username = Get(values, "username"),
            Password = Get(values, "password"),
            FlattenPriority = ParseFlattenPriority(Get(values, FlattenPriorityKey)),
        };
    }

    /// <summary>
    /// Düzleştirme ayarını çözer. Anahtar yoksa <see cref="DefaultFlattenPriority"/> döner;
    /// "off"/"none"/"false"/"no"/"0" kapatır. Seviye hem sayıyla ("4") hem adıyla ("High")
    /// yazılabilir — ayar elle de düzenlenebiliyor, tanınmayan metin sessizce varsayılana düşer.
    /// </summary>
    /// <param name="raw">Ham ayar değeri.</param>
    private static NotificationPriority? ParseFlattenPriority(string? raw)
    {
        if (raw is null)
        {
            return DefaultFlattenPriority;
        }

        if (FlattenDisabledValues.Contains(raw, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numeric)
            && Enum.IsDefined(typeof(NotificationPriority), numeric))
        {
            return (NotificationPriority)numeric;
        }

        return Enum.TryParse<NotificationPriority>(raw, ignoreCase: true, out var named)
               && Enum.IsDefined(typeof(NotificationPriority), named)
            ? named
            : DefaultFlattenPriority;
    }

    /// <summary>Ayarları JSON metnine çevirir.</summary>
    public string ToJson()
    {
        var values = new Dictionary<string, string>
        {
            ["server"] = Server,
            ["topic"] = Topic,
            [FlattenPriorityKey] = FlattenPriority is { } flatten
                ? ((int)flatten).ToString(CultureInfo.InvariantCulture)
                : "off",
        };

        if (!string.IsNullOrWhiteSpace(Token))
        {
            values["token"] = Token;
        }

        if (!string.IsNullOrWhiteSpace(Username))
        {
            values["username"] = Username;
        }

        if (!string.IsNullOrWhiteSpace(Password))
        {
            values["password"] = Password;
        }

        return JsonSerializer.Serialize(values);
    }

    private static string? Get(IReadOnlyDictionary<string, string> values, string key)
    {
        foreach (var pair in values)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(pair.Value) ? null : pair.Value.Trim();
            }
        }

        return null;
    }
}
