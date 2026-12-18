using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SoftHouse.IntegrationTests.Login;

/// <summary>One browser: it keeps the cookies of the web and of Keycloak, and follows the redirects between them.</summary>
public sealed partial class Browser(WebApplicationFactory<WebEntryPoint> web) : IDisposable
{
    private readonly HttpClient _web = web.CreateClient(
        new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri(LoginInfrastructure.WebAddress),
        }
    );

    private readonly HttpClient _keycloak = new(
        new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }
    );

    // Kept by hand: Keycloak's cookies are Secure, and unlike a browser .NET does not send those to http://localhost.
    private readonly Dictionary<string, string> _cookiesOfKeycloak = [];

    /// <summary>Everything the web has asked to keep, as it was sent.</summary>
    public List<string> CookiesOfTheWeb { get; } = [];

    /// <summary>The last page, after all redirects.</summary>
    public async Task<(Uri Address, HttpStatusCode Status, string Body)> OpenAsync(string address)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(new Uri(LoginInfrastructure.WebAddress), address)
        );
        return await FollowAsync(request);
    }

    public async Task<(Uri Address, HttpStatusCode Status, string Body)> SignInAsync(
        string account,
        string path = "/",
        string password = LoginInfrastructure.Password
    )
    {
        var page = await OpenAsync(path);
        Assert.True(IsSignInPage(page.Body), $"Not a sign-in page: {page.Address}");
        var action = WebUtility.HtmlDecode(FormAction().Match(page.Body).Groups["url"].Value);
        return await FollowAsync(
            new HttpRequestMessage(HttpMethod.Post, action)
            {
                Content = new FormUrlEncodedContent([
                    new("username", account),
                    new("password", password),
                ]),
            }
        );
    }

    /// <summary>What Keycloak asks for after a temporary password.</summary>
    public async Task<(Uri Address, HttpStatusCode Status, string Body)> ChoosePasswordAsync(
        string page,
        string password
    )
    {
        var form = PasswordForm().Match(page);
        Assert.True(form.Success, "Not a page for a new password.");
        return await FollowAsync(
            new HttpRequestMessage(HttpMethod.Post, WebUtility.HtmlDecode(form.Groups["url"].Value))
            {
                Content = new FormUrlEncodedContent([
                    new("password-new", password),
                    new("password-confirm", password),
                ]),
            }
        );
    }

    /// <summary>The names on the buttons of the demo accounts, under the sign-in form.</summary>
    public async Task<IReadOnlyList<string>> DemoAccountsAsync() =>
        [
            .. DemoForm()
                .Matches((await OpenAsync("/")).Body)
                .Select(form => form.Groups["name"].Value),
        ];

    /// <summary>A click on one of them: what its form sends, as it is on the page.</summary>
    public async Task<(Uri Address, HttpStatusCode Status, string Body)> ClickDemoAccountAsync(
        string account
    )
    {
        var form = DemoForm()
            .Matches((await OpenAsync("/")).Body)
            .Single(form => form.Groups["name"].Value == account);
        return await FollowAsync(
            new HttpRequestMessage(HttpMethod.Post, WebUtility.HtmlDecode(form.Groups["url"].Value))
            {
                Content = new FormUrlEncodedContent([
                    new("username", account),
                    new("password", WebUtility.HtmlDecode(form.Groups["password"].Value)),
                ]),
            }
        );
    }

    /// <summary>A button of the page: a form with the antiforgery token, unless another site made it.</summary>
    public async Task<(Uri Address, HttpStatusCode Status, string Body)> PressAsync(
        string path,
        bool fromAnotherSite = false
    )
    {
        var form = new Dictionary<string, string>();
        if (!fromAnotherSite)
            form["__RequestVerificationToken"] = await _web.GetStringAsync(AntiforgeryProbe.Path);
        return await FollowAsync(
            new HttpRequestMessage(
                HttpMethod.Post,
                new Uri(new Uri(LoginInfrastructure.WebAddress), path)
            )
            {
                Content = new FormUrlEncodedContent(form),
            }
        );
    }

    public static bool IsSignInPage(string body) => body.Contains("id=\"kc-form-login\"");

    public void Dispose()
    {
        _web.Dispose();
        _keycloak.Dispose();
    }

    private async Task<(Uri, HttpStatusCode, string)> FollowAsync(HttpRequestMessage request)
    {
        for (var hop = 0; hop < 10; hop++)
        {
            var address = request.RequestUri!;
            var toWeb = address.AbsoluteUri.StartsWith(
                LoginInfrastructure.WebAddress + "/",
                StringComparison.Ordinal
            );
            if (!toWeb && _cookiesOfKeycloak.Count > 0)
                request.Headers.Add(
                    "Cookie",
                    string.Join(
                        "; ",
                        _cookiesOfKeycloak.Select(cookie => $"{cookie.Key}={cookie.Value}")
                    )
                );
            var response = await (toWeb ? _web : _keycloak).SendAsync(request);
            if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
                Keep([.. cookies], toWeb);
            if (response.Headers.Location is not { } next)
                return (address, response.StatusCode, await response.Content.ReadAsStringAsync());
            request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, next));
        }
        throw new InvalidOperationException("Too many redirects.");
    }

    private void Keep(string[] cookies, bool ofTheWeb)
    {
        if (ofTheWeb)
        {
            CookiesOfTheWeb.AddRange(cookies);
            return;
        }
        foreach (var cookie in cookies)
        {
            var parts = cookie.Split(';')[0].Split('=', 2);
            if (cookie.Contains("Max-Age=0", StringComparison.OrdinalIgnoreCase))
                _cookiesOfKeycloak.Remove(parts[0]);
            else
                _cookiesOfKeycloak[parts[0]] = parts[1];
        }
    }

    [GeneratedRegex("id=\"kc-form-login\"[^>]*action=\"(?<url>[^\"]+)\"")]
    private static partial Regex FormAction();

    [GeneratedRegex("id=\"kc-passwd-update-form\"[^>]*action=\"(?<url>[^\"]+)\"")]
    private static partial Regex PasswordForm();

    [GeneratedRegex(
        "<form action=\"(?<url>[^\"]+)\" method=\"post\">\\s*"
            + "<input type=\"hidden\" name=\"username\" value=\"(?<name>[^\"]+)\">\\s*"
            + "<input type=\"hidden\" name=\"password\" value=\"(?<password>[^\"]+)\">"
    )]
    private static partial Regex DemoForm();
}
