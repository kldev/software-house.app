using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Security;
using SoftHouse.Web.Features.SignIn;
using SoftHouse.Web.Session;
using StackExchange.Redis;

namespace SoftHouse.IntegrationTests.Login;

/// <summary>The web with the real Keycloak and Redis: from the sign-in page to the end of the session.</summary>
[Collection(LoginCollection.Name)]
public sealed class WebSessionTests(LoginInfrastructure infrastructure) : IAsyncLifetime
{
    private readonly MovableTime _time = new();
    private WebApplicationFactory<WebEntryPoint> _web = null!;

    private SessionStore Store => _web.Services.GetRequiredService<SessionStore>();

    private SessionTokens Tokens => _web.Services.GetRequiredService<SessionTokens>();

    private IDatabase Redis =>
        _web.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();

    public async Task InitializeAsync()
    {
        _web = new WebApplicationFactory<WebEntryPoint>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting(
                "ConnectionStrings:Redis",
                infrastructure.Redis + ",allowAdmin=true"
            );
            builder.UseSetting("Login:Authority", infrastructure.Authority);
            // Keycloak has no HTTPS here. That the cookies are Secure without it as well is in Web.Tests.
            builder.UseSetting("Login:RequireHttps", "false");
            builder.UseSetting("Login:ClientSecret", LoginInfrastructure.WebClientSecret);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(_time);
                services.AddSingleton<IStartupFilter, AntiforgeryProbe>();
            });
        });
        await Redis.ExecuteAsync("FLUSHALL");
    }

    public async Task DisposeAsync() => await _web.DisposeAsync();

    [Fact]
    public async Task Somebody_new_chooses_their_own_password_and_is_signed_in_as_that_person()
    {
        var ivy = new Person(
            Guid.CreateVersion7(),
            Guid.NewGuid(),
            "Ivy Example",
            $"{Guid.NewGuid():N}@example.com",
            [Roles.Developer]
        );
        await infrastructure.Accounts.SynchronizeAsync(ivy, CancellationToken.None);
        await infrastructure.Accounts.SetTemporaryPasswordAsync(
            ivy.Id,
            "temporary",
            CancellationToken.None
        );
        using var browser = new Browser(_web);

        var page = await browser.SignInAsync(ivy.Email, password: "temporary");
        Assert.Empty(await Store.ListAsync(ivy.Id.ToString()));
        page = await browser.ChoosePasswordAsync(page.Body, "own-password");

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal(new Uri(LoginInfrastructure.WebAddress), page.Address);
        // The web knows them by our id, not by the one Keycloak made.
        var session = Assert.Single(await Store.ListAsync(ivy.Id.ToString()));
        Assert.Equal("Ivy Example", (await Store.FindAsync(session))!.Principal.Identity!.Name);
    }

    [Fact]
    public async Task Blocking_somebody_ends_their_session_with_the_next_renewal()
    {
        var eli = new Person(
            Guid.CreateVersion7(),
            Guid.NewGuid(),
            "Eli Example",
            $"{Guid.NewGuid():N}@example.com",
            [Roles.Developer]
        );
        await infrastructure.Accounts.SynchronizeAsync(eli, CancellationToken.None);
        await infrastructure.Accounts.SetTemporaryPasswordAsync(
            eli.Id,
            "temporary",
            CancellationToken.None
        );
        using var browser = new Browser(_web);
        var page = await browser.SignInAsync(eli.Email, password: "temporary");
        await browser.ChoosePasswordAsync(page.Body, "own-password");
        var (id, ticket) = await OnlySessionAsync();

        await infrastructure.Accounts.SynchronizeAsync(
            eli with
            {
                IsBlocked = true,
            },
            CancellationToken.None
        );
        // Unblocking does not bring the old session back.
        await infrastructure.Accounts.SynchronizeAsync(eli, CancellationToken.None);

        Assert.Equal(HttpStatusCode.BadRequest, await RefreshAtKeycloakAsync(ticket));
        _time.Move(TimeSpan.FromMinutes(9.5));
        await Assert.ThrowsAsync<SessionEndedException>(() =>
            Tokens.GetAccessTokenAsync(id, eli.Id.ToString(), CancellationToken.None)
        );
        Assert.Null(await Store.FindAsync(id));
    }

    [Fact]
    public async Task Signing_in_opens_the_page_that_was_asked_for()
    {
        using var browser = new Browser(_web);

        var page = await browser.SignInAsync("ann-is-not-here", "/opportunities");
        Assert.True(Browser.IsSignInPage(page.Body));

        page = await browser.SignInAsync("mia", "/opportunities?mine=true");
        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal("/opportunities?mine=true", page.Address.PathAndQuery);
    }

    [Fact]
    public async Task One_click_on_a_demo_account_signs_that_person_in()
    {
        using var browser = new Browser(_web);
        Assert.Equal(RealmTests.Accounts.Order(), (await browser.DemoAccountsAsync()).Order());

        var page = await browser.ClickDemoAccountAsync("pat");

        Assert.Equal(new Uri(LoginInfrastructure.WebAddress + "/"), page.Address);
        var (_, ticket) = await OnlySessionAsync();
        Assert.Equal("Pat Planner", ticket.Principal.Identity?.Name);
    }

    [Fact]
    public async Task The_browser_gets_a_secure_cookie_and_no_token_and_redis_nothing_readable()
    {
        using var browser = new Browser(_web);

        var page = await browser.SignInAsync("mia");

        var cookie = Assert.Single(browser.CookiesOfTheWeb, value =>
            value.StartsWith(SetupLogin.CookieName + "=", StringComparison.Ordinal)
        );
        Assert.Contains("; secure", cookie);
        Assert.Contains("; httponly", cookie);
        Assert.Contains("; samesite=lax", cookie);

        var (id, ticket) = await OnlySessionAsync();
        var access = ticket.Properties.GetTokenValue("access_token")!;
        var refresh = ticket.Properties.GetTokenValue("refresh_token")!;
        string stored = (await Redis.StringGetAsync($"softhouse:session:{id}"))!;
        foreach (var token in new[] { access, refresh })
        {
            Assert.DoesNotContain(token, page.Body);
            Assert.DoesNotContain(token, stored);
            Assert.DoesNotContain(ticket.Principal.Claims, claim => claim.Value == token);
        }
        Assert.DoesNotContain("Mia", stored);
        var left = await Redis.KeyTimeToLiveAsync($"softhouse:session:{id}");
        Assert.InRange(left!.Value, TimeSpan.FromMinutes(55), TimeSpan.FromHours(1));
    }

    [Fact]
    public async Task Pages_asking_at_once_renew_the_token_once_and_it_can_be_renewed_again()
    {
        using var browser = new Browser(_web);
        await browser.SignInAsync("mia");
        var (id, ticket) = await OnlySessionAsync();
        var mia = SessionStore.UserId(ticket)!;
        var first = await Tokens.GetAccessTokenAsync(id, mia, CancellationToken.None);
        Assert.Equal(ticket.Properties.GetTokenValue("access_token"), first);

        // A refresh token used twice would end the session, so the second round proves there was one use.
        var previous = first;
        for (var round = 0; round < 2; round++)
        {
            _time.Move(TimeSpan.FromMinutes(9.5));
            var tokens = await Task.WhenAll(
                Enumerable
                    .Range(0, 10)
                    .Select(_ => Tokens.GetAccessTokenAsync(id, mia, CancellationToken.None))
            );

            var renewed = Assert.Single(tokens.Distinct());
            Assert.NotEqual(previous, renewed);
            previous = renewed;
        }
    }

    [Fact]
    public async Task A_page_does_not_get_the_token_of_somebody_else_who_signed_in_since()
    {
        using var browser = new Browser(_web);
        await browser.SignInAsync("mia");
        var (id, _) = await OnlySessionAsync();

        await Assert.ThrowsAsync<SessionEndedException>(() =>
            Tokens.GetAccessTokenAsync(id, Guid.NewGuid().ToString(), CancellationToken.None)
        );
    }

    [Fact]
    public async Task Signing_out_ends_the_session_here_and_at_keycloak()
    {
        using var browser = new Browser(_web);
        await browser.SignInAsync("mia");
        var (id, ticket) = await OnlySessionAsync();

        var refused = await browser.PressAsync(SignInEndpoints.SignOutPath, fromAnotherSite: true);
        Assert.Equal(HttpStatusCode.BadRequest, refused.Status);
        Assert.NotNull(await Store.FindAsync(id));

        var after = await browser.PressAsync(SignInEndpoints.SignOutPath);

        Assert.True(Browser.IsSignInPage(after.Body), after.Address.ToString());
        Assert.Null(await Store.FindAsync(id));
        Assert.Equal(HttpStatusCode.BadRequest, await RefreshAtKeycloakAsync(ticket));
        // A refresh that was on its way does not bring the session back.
        Assert.False(await Store.UpdateAsync(id, ticket));
        Assert.Null(await Store.FindAsync(id));
    }

    [Fact]
    public async Task Signing_out_everywhere_ends_the_other_browsers_too_but_only_of_that_person()
    {
        using var laptop = new Browser(_web);
        using var phone = new Browser(_web);
        using var somebodyElse = new Browser(_web);
        await laptop.SignInAsync("mia");
        await phone.SignInAsync("mia");
        await somebodyElse.SignInAsync("sam");

        await laptop.PressAsync(SignInEndpoints.SignOutEverywherePath);

        // Keycloak asks for the password: without that the phone would be signed in again by itself.
        Assert.True(Browser.IsSignInPage((await phone.OpenAsync("/")).Body));
        Assert.True(Browser.IsSignInPage((await laptop.OpenAsync("/")).Body));
        Assert.Equal("/", (await somebodyElse.OpenAsync("/")).Address.PathAndQuery);
    }

    [Fact]
    public async Task A_session_ended_at_keycloak_ends_here_with_the_next_renewal()
    {
        using var browser = new Browser(_web);
        await browser.SignInAsync("mia");
        var (id, ticket) = await OnlySessionAsync();
        Assert.Equal(HttpStatusCode.OK, await RefreshAtKeycloakAsync(ticket));
        _time.Move(TimeSpan.FromMinutes(9.5));

        // The refresh token was used above, so to Keycloak this is a stolen one.
        await Assert.ThrowsAsync<SessionEndedException>(() =>
            Tokens.GetAccessTokenAsync(id, SessionStore.UserId(ticket)!, CancellationToken.None)
        );

        Assert.Null(await Store.FindAsync(id));
    }

    private async Task<(string Id, AuthenticationTicket Ticket)> OnlySessionAsync()
    {
        var endpoint = Redis.Multiplexer.GetEndPoints().Single();
        var key = Assert.Single(
            Redis.Multiplexer.GetServer(endpoint).Keys(pattern: "softhouse:session:*").ToList()
        );
        var id = key.ToString()["softhouse:session:".Length..];
        return (id, (await Store.FindAsync(id))!);
    }

    private async Task<HttpStatusCode> RefreshAtKeycloakAsync(AuthenticationTicket ticket)
    {
        var response = await infrastructure.Http.PostAsync(
            $"{infrastructure.Authority}/protocol/openid-connect/token",
            new FormUrlEncodedContent([
                new("grant_type", "refresh_token"),
                new("client_id", "softhouse-web"),
                new("client_secret", LoginInfrastructure.WebClientSecret),
                new("refresh_token", ticket.Properties.GetTokenValue("refresh_token")!),
            ])
        );
        return response.StatusCode;
    }

    private sealed class MovableTime : TimeProvider
    {
        private TimeSpan _moved;

        public void Move(TimeSpan by) => _moved += by;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _moved;
    }
}
