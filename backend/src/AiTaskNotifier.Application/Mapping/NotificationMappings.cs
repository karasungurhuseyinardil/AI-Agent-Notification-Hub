using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Mapping;

/// <summary>
/// Bildirim varlıklarını dış temsillere çevirir.
/// </summary>
public static class NotificationMappings
{
    /// <summary>Ayarlarda maskelenecek anahtar parçaları.</summary>
    private static readonly string[] SecretKeyFragments = ["token", "secret", "password", "apikey", "key"];

    /// <summary>Bildirim kaydını dış temsile çevirir.</summary>
    /// <param name="record">Kaynak kayıt.</param>
    public static NotificationResponse ToResponse(this NotificationRecord record) => new(
        record.Id,
        record.TaskRunId,
        record.Channel,
        record.Title,
        record.Body,
        record.Priority,
        record.Status,
        record.AttemptCount,
        record.SentAt,
        record.LastError,
        record.CreatedAt,
        record.ClickUrl);

    /// <summary>
    /// Kanal yapılandırmasını dış temsile çevirir; sır içerdiği anlaşılan ayarları maskeler.
    /// </summary>
    /// <param name="config">Kaynak yapılandırma.</param>
    /// <param name="isProviderRegistered">Kanal için kayıtlı sağlayıcı var mı.</param>
    public static NotificationChannelResponse ToResponse(
        this NotificationChannelConfig config,
        bool isProviderRegistered)
    {
        var settings = JsonDictionary.Deserialize(config.SettingsJson)
            .ToDictionary(pair => pair.Key, pair => Mask(pair.Key, pair.Value));

        return new NotificationChannelResponse(
            config.Id,
            config.Channel,
            config.Name,
            config.IsEnabled,
            settings,
            ParseTriggerStatuses(config.TriggerStatuses),
            config.MinimumPriority,
            isProviderRegistered);
    }

    /// <summary>Virgülle ayrılmış durum listesini çözer.</summary>
    /// <param name="value">Kaynak metin.</param>
    public static IReadOnlyList<TaskRunStatus> ParseTriggerStatuses(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        var result = new List<TaskRunStatus>();

        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (EnumParser.TryParse<TaskRunStatus>(part, out var status))
            {
                result.Add(status);
            }
        }

        return result;
    }

    private static string Mask(string key, string value)
    {
        if (value.Length == 0)
        {
            return value;
        }

        var isSecret = SecretKeyFragments.Any(fragment =>
            key.Contains(fragment, StringComparison.OrdinalIgnoreCase));

        if (!isSecret)
        {
            return value;
        }

        return value.Length <= 4 ? "****" : $"****{value[^4..]}";
    }
}
