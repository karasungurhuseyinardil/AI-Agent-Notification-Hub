using System.Text.Json;
using AiTaskNotifier.Application.Common;

namespace AiTaskNotifier.Infrastructure.Notifications.Ntfy;

/// <summary>
/// Bir ntfy kanalının ayarları. <see cref="Domain.Entities.NotificationChannelConfig.SettingsJson"/>
/// içinden çözülür.
/// </summary>
public sealed class NtfySettings
{
    /// <summary>Varsayılan ntfy sunucusu.</summary>
    public const string DefaultServer = "https://ntfy.sh";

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

    /// <summary>Ayarların gönderim için yeterli olup olmadığını söyler.</summary>
    public bool IsValid => !string.IsNullOrWhiteSpace(Topic) && Uri.TryCreate(Server, UriKind.Absolute, out _);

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
        };
    }

    /// <summary>Ayarları JSON metnine çevirir.</summary>
    public string ToJson()
    {
        var values = new Dictionary<string, string> { ["server"] = Server, ["topic"] = Topic };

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
