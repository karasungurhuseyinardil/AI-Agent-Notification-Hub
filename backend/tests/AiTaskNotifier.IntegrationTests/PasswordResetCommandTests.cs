using System.Net;
using AiTaskNotifier.Api.Setup;
using AiTaskNotifier.Infrastructure.Persistence;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>Sunucu başından parola sıfırlama komutu.</summary>
public sealed class PasswordResetCommandTests
{
    private const string NewPassword = "yepyeni-uzun-parola";

    private static async Task<int> RunAsync(ApiFactory factory, string? email, params string[] answers)
    {
        var queue = new Queue<string>(answers);
        return await PasswordResetCommand.RunAsync(factory.Services, email, _ => queue.Dequeue(), TextWriter.Null);
    }

    private static async Task<HttpStatusCode> SignInAsync(ApiFactory factory, string password)
    {
        using var client = factory.CreateCookieClient();
        return (await client.PostJsonAsync("/api/auth/login", new { email = ApiFactory.UserEmail, password })).StatusCode;
    }

    [Fact]
    public async Task Yeni_parola_gecerli_olur_ve_hesap_kilidi_acilir()
    {
        using var factory = new ApiFactory();
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await context.Users.SingleAsync()).LockedUntil = DateTimeOffset.UtcNow.AddMinutes(15);
            await context.SaveChangesAsync();
        }

        (await SignInAsync(factory, ApiFactory.UserPassword)).ShouldNotBe(HttpStatusCode.OK);

        (await RunAsync(factory, ApiFactory.UserEmail.ToUpperInvariant(), NewPassword, NewPassword)).ShouldBe(0);

        using var signedIn = await factory.CreateSignedInClientAsync(password: NewPassword);
        (await signedIn.GetAsync("/api/auth/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Hatali_girdi_eski_parolayi_bozmaz()
    {
        using var factory = new ApiFactory();

        (await RunAsync(factory, null)).ShouldBe(2);
        (await RunAsync(factory, "yok@atn.local")).ShouldBe(1);
        (await RunAsync(factory, ApiFactory.UserEmail, "kisa")).ShouldBe(1);
        (await RunAsync(factory, ApiFactory.UserEmail, NewPassword, NewPassword + "x")).ShouldBe(1);

        (await SignInAsync(factory, ApiFactory.UserPassword)).ShouldBe(HttpStatusCode.OK);
    }
}
