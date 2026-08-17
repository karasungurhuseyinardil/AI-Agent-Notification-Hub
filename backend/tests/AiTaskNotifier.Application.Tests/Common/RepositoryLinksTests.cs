using AiTaskNotifier.Application.Common;
using Shouldly;

namespace AiTaskNotifier.Application.Tests.Common;

public sealed class RepositoryLinksTests
{
    [Theory]
    [InlineData("git@github.com:sahip/depo.git", "https://github.com/sahip/depo")]
    [InlineData("https://github.com/sahip/depo.git", "https://github.com/sahip/depo")]
    [InlineData("https://github.com/sahip/depo", "https://github.com/sahip/depo")]
    [InlineData("ssh://git@gitlab.com/grup/alt/depo.git", "https://gitlab.com/grup/alt/depo")]
    [InlineData("git@gitlab.example.com:grup/depo.git", "https://gitlab.example.com/grup/depo")]
    public void WebUrl_ssh_ve_https_adresleri_tarayici_adresine_cevirir(string remote, string expected)
    {
        RepositoryLinks.WebUrl(remote).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void WebUrl_bos_adres_icin_null_doner(string? remote)
    {
        RepositoryLinks.WebUrl(remote).ShouldBeNull();
    }

    [Fact]
    public void CommitUrl_github_ve_gitlab_yollarini_ayirir()
    {
        // GitLab tüm alt yollarını "/-/" altında tutuyor; ayırıcı olmadan adres aynı adı
        // taşıyan bir alt gruba çözülebiliyor.
        RepositoryLinks.CommitUrl("git@github.com:sahip/depo.git", "abc1234")
            .ShouldBe("https://github.com/sahip/depo/commit/abc1234");

        RepositoryLinks.CommitUrl("git@gitlab.com:grup/depo.git", "abc1234")
            .ShouldBe("https://gitlab.com/grup/depo/-/commit/abc1234");
    }

    [Fact]
    public void BranchUrl_egik_cizgili_dal_adini_bozmaz()
    {
        RepositoryLinks.BranchUrl("https://github.com/sahip/depo", "feature/yeni-ekran")
            .ShouldBe("https://github.com/sahip/depo/tree/feature/yeni-ekran");
    }

    [Fact]
    public void PullRequestUrl_saglayiciya_gore_yol_secer()
    {
        RepositoryLinks.PullRequestUrl("https://github.com/sahip/depo", "42")
            .ShouldBe("https://github.com/sahip/depo/pull/42");

        RepositoryLinks.PullRequestUrl("https://gitlab.com/grup/depo", "42")
            .ShouldBe("https://gitlab.com/grup/depo/-/merge_requests/42");
    }

    [Fact]
    public void Taninmayan_sunucuda_yol_uydurmaz()
    {
        // Depo adresi biliniyor ama commit yolunun nasıl kurulduğu bilinmiyor; uydurulan
        // yol çalışmayan bir bağlantı demek olurdu.
        RepositoryLinks.WebUrl("git@kendi-sunucum.local:takim/depo.git")
            .ShouldBe("https://kendi-sunucum.local/takim/depo");

        RepositoryLinks.CommitUrl("git@kendi-sunucum.local:takim/depo.git", "abc1234").ShouldBeNull();
        RepositoryLinks.BranchUrl("git@kendi-sunucum.local:takim/depo.git", "main").ShouldBeNull();
    }

    [Fact]
    public void Eksik_parcalar_baglanti_uretmez()
    {
        RepositoryLinks.CommitUrl("https://github.com/sahip/depo", null).ShouldBeNull();
        RepositoryLinks.BranchUrl(null, "main").ShouldBeNull();
        RepositoryLinks.PullRequestUrl("https://github.com/sahip/depo", "PR-12").ShouldBeNull();
    }
}
