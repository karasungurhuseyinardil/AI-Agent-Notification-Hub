using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AiTaskNotifier.IntegrationTests.Infrastructure;

/// <summary>
/// API'nin serileştirme ayarlarını yansıtan test yardımcıları.
/// </summary>
public static class TestJson
{
    /// <summary>Uygulamanın kullandığı ayarların aynısı: camelCase + metin enum.</summary>
    public static readonly JsonSerializerOptions Json = CreateOptions();

    /// <summary>Gövdeyi verilen türe çözer.</summary>
    /// <typeparam name="T">Hedef tür.</typeparam>
    /// <param name="response">HTTP yanıtı.</param>
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);

        var body = await response.Content.ReadAsStringAsync();

        return JsonSerializer.Deserialize<T>(body, Json)
               ?? throw new InvalidOperationException($"Yanıt {typeof(T).Name} olarak çözülemedi: {body}");
    }

    /// <summary>JSON gövdeli POST gönderir.</summary>
    /// <param name="client">HTTP istemcisi.</param>
    /// <param name="url">Hedef adres.</param>
    /// <param name="payload">Gövde.</param>
    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string url, object payload)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.PostAsJsonAsync(url, payload, Json);
    }

    /// <summary>JSON gövdeli PUT gönderir.</summary>
    /// <param name="client">HTTP istemcisi.</param>
    /// <param name="url">Hedef adres.</param>
    /// <param name="payload">Gövde.</param>
    public static Task<HttpResponseMessage> PutJsonAsync(this HttpClient client, string url, object payload)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.PutAsJsonAsync(url, payload, Json);
    }

    /// <summary>JSON gövdeli PATCH gönderir.</summary>
    /// <param name="client">HTTP istemcisi.</param>
    /// <param name="url">Hedef adres.</param>
    /// <param name="payload">Gövde.</param>
    public static Task<HttpResponseMessage> PatchJsonAsync(this HttpClient client, string url, object payload)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.PatchAsJsonAsync(url, payload, Json);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
