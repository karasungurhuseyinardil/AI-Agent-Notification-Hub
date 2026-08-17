using System.Net;
using System.Text.Json;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Infrastructure.Notifications.Git;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// GitHub ve GitLab yorum kanalları. Gerçek servise çıkılmıyor; giden istek yakalanıp
/// adresi, kimlik başlığı ve gövdesi doğrulanıyor.
/// </summary>
public sealed class GitCommentProviderTests
{
    private static NotificationMessage Message(
        string settingsJson,
        string? pullRequestNumber = "42",
        string? clickUrl = "https://atn.test/tasks/abc") =>
        new(
            Guid.NewGuid(),
            NotificationChannel.GitHub,
            "🟢 Cosmalyze · Build",
            "Görev tamamlandı\nSüre: 18 dakika",
            NotificationPriority.Default,
            [],
            clickUrl,
            settingsJson,
            pullRequestNumber is null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string> { ["pullRequestNumber"] = pullRequestNumber });

    [Fact]
    public async Task GitHub_yorumu_pull_request_uc_noktasina_yazar()
    {
        var handler = new CapturingHandler();
        var provider = new GitHubCommentProvider(handler.Factory, NullLogger<GitHubCommentProvider>.Instance);

        var result = await provider.SendAsync(
            Message("""{"repository":"sahip/depo","token":"ghp_test"}"""));

        result.IsSuccess.ShouldBeTrue();

        // GitHub'da pull request yorumları issue uç noktasını paylaşır.
        handler.Request!.RequestUri!.ToString()
            .ShouldBe("https://api.github.com/repos/sahip/depo/issues/42/comments");

        handler.Request.Headers.Authorization!.Scheme.ShouldBe("Bearer");
        handler.Request.Headers.Authorization.Parameter.ShouldBe("ghp_test");

        var body = JsonDocument.Parse(handler.Body!).RootElement.GetProperty("body").GetString()!;
        body.ShouldContain("**🟢 Cosmalyze · Build**");
        body.ShouldContain("Görev tamamlandı");
        body.ShouldContain("[Görev ayrıntısı](https://atn.test/tasks/abc)");
    }

    [Fact]
    public async Task GitLab_notu_merge_request_uc_noktasina_yazar()
    {
        var handler = new CapturingHandler();
        var provider = new GitLabCommentProvider(handler.Factory, NullLogger<GitLabCommentProvider>.Instance);

        var result = await provider.SendAsync(
            Message("""{"repository":"grup/depo","token":"glpat_test"}"""));

        result.IsSuccess.ShouldBeTrue();

        // GitLab proje yolunu kodlanmış bekliyor.
        handler.Request!.RequestUri!.ToString()
            .ShouldBe("https://gitlab.com/api/v4/projects/grup%2Fdepo/merge_requests/42/notes");

        handler.Request.Headers.GetValues("PRIVATE-TOKEN").ShouldContain("glpat_test");
    }

    [Fact]
    public async Task Gorevde_pr_yoksa_yedek_issue_numarasina_yazar()
    {
        var handler = new CapturingHandler();
        var provider = new GitLabCommentProvider(handler.Factory, NullLogger<GitLabCommentProvider>.Instance);

        var result = await provider.SendAsync(
            Message("""{"repository":"grup/depo","token":"t","issueNumber":"7"}""", pullRequestNumber: null));

        result.IsSuccess.ShouldBeTrue();

        // Yedek numara bir issue: merge request uç noktasına yazmak 404 verirdi.
        handler.Request!.RequestUri!.ToString()
            .ShouldBe("https://gitlab.com/api/v4/projects/grup%2Fdepo/issues/7/notes");
    }

    [Fact]
    public async Task Hedef_yoksa_istek_atilmaz_ve_kalici_hata_doner()
    {
        var handler = new CapturingHandler();
        var provider = new GitHubCommentProvider(handler.Factory, NullLogger<GitHubCommentProvider>.Instance);

        var result = await provider.SendAsync(
            Message("""{"repository":"sahip/depo","token":"t"}""", pullRequestNumber: null));

        result.IsSuccess.ShouldBeFalse();

        // Kalıcı: hedefsiz kaydı yeniden denemek her turda aynı sonucu verirdi.
        result.IsRetryable.ShouldBeFalse();
        handler.Request.ShouldBeNull();
    }

    [Fact]
    public async Task Eksik_ayar_kalici_hata_doner()
    {
        var handler = new CapturingHandler();
        var provider = new GitHubCommentProvider(handler.Factory, NullLogger<GitHubCommentProvider>.Instance);

        var result = await provider.SendAsync(Message("""{"repository":"sahip/depo"}"""));

        result.IsSuccess.ShouldBeFalse();
        result.IsRetryable.ShouldBeFalse();
        result.Error!.ShouldContain("token");
        handler.Request.ShouldBeNull();
    }

    [Fact]
    public async Task Sunucu_hatasi_gecici_sayilir()
    {
        var handler = new CapturingHandler(HttpStatusCode.ServiceUnavailable);
        var provider = new GitHubCommentProvider(handler.Factory, NullLogger<GitHubCommentProvider>.Instance);

        var result = await provider.SendAsync(Message("""{"repository":"sahip/depo","token":"t"}"""));

        result.IsSuccess.ShouldBeFalse();
        result.IsRetryable.ShouldBeTrue();
    }

    [Fact]
    public async Task Yetki_hatasi_kalici_sayilir()
    {
        var handler = new CapturingHandler(HttpStatusCode.Unauthorized);
        var provider = new GitHubCommentProvider(handler.Factory, NullLogger<GitHubCommentProvider>.Instance);

        var result = await provider.SendAsync(Message("""{"repository":"sahip/depo","token":"t"}"""));

        // Geçersiz jetonu yeniden denemek yalnızca kotayı yakar.
        result.IsRetryable.ShouldBeFalse();
    }

    /// <summary>Giden isteği yakalayan, ağa çıkmayan HTTP işleyici.</summary>
    private sealed class CapturingHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;

        public CapturingHandler(HttpStatusCode statusCode = HttpStatusCode.Created) => _statusCode = statusCode;

        public HttpRequestMessage? Request { get; private set; }

        public string? Body { get; private set; }

        public IHttpClientFactory Factory => new StubFactory(this);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;

            if (request.Content is not null)
            {
                Body = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return new HttpResponseMessage(_statusCode) { Content = new StringContent("{}") };
        }

        private sealed class StubFactory : IHttpClientFactory
        {
            private readonly HttpMessageHandler _handler;

            public StubFactory(HttpMessageHandler handler) => _handler = handler;

            public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
        }
    }
}
