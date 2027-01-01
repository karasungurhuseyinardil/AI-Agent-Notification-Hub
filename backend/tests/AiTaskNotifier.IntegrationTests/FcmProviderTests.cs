using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Infrastructure.Notifications.Fcm;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Firebase sağlayıcısı. Google'a çıkılmıyor; giden istekler yakalanıp imza, adres ve gövde
/// doğrulanıyor.
/// </summary>
public sealed class FcmProviderTests
{
    private static readonly Guid TaskId = Guid.NewGuid();

    private static NotificationMessage Message(NotificationPriority priority = NotificationPriority.Default) => new(
        Guid.NewGuid(),
        NotificationChannel.MobileApp,
        "🟢 AcmeStore · Build",
        "Görev tamamlandı",
        priority,
        [],
        null,
        """{"token":"cihaz","platform":"android"}""",
        null,
        TaskId);

    private static (FcmNotificationProvider Provider, RSA Key) Create(FakeGoogle google, bool base64 = false)
    {
        var key = RSA.Create(2048);
        var json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["project_id"] = "atn-deneme",
            ["client_email"] = "atn@atn-deneme.iam.gserviceaccount.com",
            ["private_key"] = key.ExportPkcs8PrivateKeyPem(),
            ["token_uri"] = "https://oauth2.googleapis.com/token",
        });

        return (Create(google, base64 ? Convert.ToBase64String(Encoding.UTF8.GetBytes(json)) : json), key);
    }

    private static FcmNotificationProvider Create(FakeGoogle google, string? serviceAccount)
    {
        var options = Options.Create(new FcmOptions { ServiceAccountJson = serviceAccount });
        var credentials = new FcmCredentials(options, NullLogger<FcmCredentials>.Instance);
        return new FcmNotificationProvider(google, credentials, new FixedClock(), NullLogger<FcmNotificationProvider>.Instance);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Servis_hesabiyla_imzali_belirtec_alip_dogru_govdeyi_gonderir(bool base64)
    {
        var google = new FakeGoogle();
        var (provider, key) = Create(google, base64);

        var result = await provider.SendAsync(Message());

        result.IsSuccess.ShouldBeTrue();
        result.ProviderMessageId.ShouldBe("projects/atn-deneme/messages/1");

        // İmza gerçekten servis hesabının anahtarıyla doğrulanmalı; Google da bunu yapacak.
        var assertion = google.TokenBodies.Single().Split("assertion=")[1];
        var parts = assertion.Split('.');
        key.VerifyData(
            Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"),
            Decode(parts[2]),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1).ShouldBeTrue();

        var claims = JsonDocument.Parse(Decode(parts[1])).RootElement;
        claims.GetProperty("iss").GetString().ShouldBe("atn@atn-deneme.iam.gserviceaccount.com");
        claims.GetProperty("aud").GetString().ShouldBe("https://oauth2.googleapis.com/token");

        var (uri, authorization, body) = google.Sends.Single();
        uri.ShouldBe("https://fcm.googleapis.com/v1/projects/atn-deneme/messages:send");
        authorization.ShouldBe("Bearer erisim-1");

        var message = JsonDocument.Parse(body).RootElement.GetProperty("message");
        message.GetProperty("fid").GetString().ShouldBe("cihaz");
        message.GetProperty("notification").GetProperty("title").GetString().ShouldBe("🟢 AcmeStore · Build");
        message.GetProperty("data").GetProperty("taskRunId").GetString().ShouldBe(TaskId.ToString());

        // Görev başına tek bildirim: sonraki durum öncekinin yerine geçer.
        var android = message.GetProperty("android");
        android.GetProperty("collapse_key").GetString().ShouldBe(TaskId.ToString());
        android.GetProperty("notification").GetProperty("tag").GetString().ShouldBe(TaskId.ToString());
        android.GetProperty("notification").GetProperty("channel_id").GetString().ShouldBe("atn_tasks");
    }

    [Fact]
    public async Task Dusuk_oncelik_sessiz_kanala_gider()
    {
        var google = new FakeGoogle();
        var (provider, _) = Create(google);

        await provider.SendAsync(Message(NotificationPriority.Low));

        var android = JsonDocument.Parse(google.Sends.Single().Body).RootElement.GetProperty("message").GetProperty("android");
        android.GetProperty("priority").GetString().ShouldBe("normal");
        android.GetProperty("notification").GetProperty("channel_id").GetString().ShouldBe("atn_quiet");
    }

    [Fact]
    public async Task Erisim_belirteci_onbellege_alinir_401_gelince_yenilenir()
    {
        var google = new FakeGoogle();
        var (provider, _) = Create(google);

        await provider.SendAsync(Message());
        await provider.SendAsync(Message());
        google.TokenBodies.Count.ShouldBe(1);

        google.Reply = (HttpStatusCode.Unauthorized, "{}");
        (await provider.SendAsync(Message())).IsRetryable.ShouldBeTrue();

        google.Reply = (HttpStatusCode.OK, "{}");
        (await provider.SendAsync(Message())).IsSuccess.ShouldBeTrue();
        google.TokenBodies.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "UNREGISTERED", false, true)]
    [InlineData(HttpStatusCode.NotFound, "NOT_FOUND", false, false)]
    [InlineData(HttpStatusCode.BadRequest, "INVALID_ARGUMENT", false, false)]
    [InlineData(HttpStatusCode.TooManyRequests, "QUOTA_EXCEEDED", true, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "UNAVAILABLE", true, false)]
    public async Task Hata_turu_dogru_siniflanir(HttpStatusCode status, string code, bool retryable, bool gone)
    {
        var google = new FakeGoogle { Reply = (status, """{"error":{"details":[{"errorCode":"CODE"}]}}""".Replace("CODE", code)) };
        var (provider, _) = Create(google);

        var result = await provider.SendAsync(Message());

        result.IsSuccess.ShouldBeFalse();
        result.IsRetryable.ShouldBe(retryable);
        result.IsTargetGone.ShouldBe(gone);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bozuk")]
    [InlineData("""{"project_id":"x"}""")]
    [InlineData("""{"project_id":"x","client_email":"y","private_key":"bozuk"}""")]
    public async Task Bozuk_ya_da_eksik_servis_hesabi_uygulamayi_dusurmez(string? serviceAccount)
    {
        var google = new FakeGoogle();

        var result = await Create(google, serviceAccount).SendAsync(Message());

        result.IsSuccess.ShouldBeFalse();
        result.IsRetryable.ShouldBeFalse();
        google.Sends.ShouldBeEmpty();
    }

    private static byte[] Decode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(padded.PadRight(padded.Length + ((4 - (padded.Length % 4)) % 4), '='));
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTimeOffset UtcNow { get; } = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeGoogle : HttpMessageHandler, IHttpClientFactory
    {
        public List<string> TokenBodies { get; } = [];

        public List<(string Uri, string Authorization, string Body)> Sends { get; } = [];

        public (HttpStatusCode Status, string Body) Reply { get; set; } =
            (HttpStatusCode.OK, """{"name":"projects/atn-deneme/messages/1"}""");

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);

            if (request.RequestUri!.Host == "oauth2.googleapis.com")
            {
                TokenBodies.Add(body);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($$"""{"access_token":"erisim-{{TokenBodies.Count}}","expires_in":3600}"""),
                };
            }

            Sends.Add((request.RequestUri.ToString(), request.Headers.Authorization!.ToString(), body));
            return new HttpResponseMessage(Reply.Status) { Content = new StringContent(Reply.Body) };
        }
    }
}
