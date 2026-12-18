using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SoftHouse.People.Infrastructure.Keycloak;
using Testcontainers.Redis;

namespace SoftHouse.IntegrationTests.Login;

/// <summary>The real Keycloak with the realm and the accounts of the repository, and a Redis.</summary>
// ReSharper disable once ClassNeverInstantiated.Global - created by xUnit
public sealed class LoginInfrastructure : IAsyncLifetime
{
    public const string Password = "test-only-password";
    public const string WebClientSecret = "test-only-web-client";
    public const string AccountsClientSecret = "test-only-accounts";

    /// <summary>The address of the web in these tests; Keycloak sends people back only there.</summary>
    public const string WebAddress = "https://localhost";

    private readonly IContainer _keycloak = new ContainerBuilder("quay.io/keycloak/keycloak:26.8.3")
        .WithCommand("start-dev", "--import-realm")
        .WithEnvironment("KC_HEALTH_ENABLED", "true")
        .WithEnvironment("DEMO_USER_PASSWORD", Password)
        .WithEnvironment("WEB_CLIENT_SECRET", WebClientSecret)
        .WithEnvironment("ACCOUNTS_CLIENT_SECRET", AccountsClientSecret)
        .WithEnvironment("WEB_ADDRESS", WebAddress)
        .WithResourceMapping(
            FilePath.Of(FileOf("softhouse-realm.json")),
            DirectoryPath.Of("/opt/keycloak/data/import/")
        )
        .WithResourceMapping(
            DirectoryPath.Of(FileOf("themes/softhouse")),
            DirectoryPath.Of("/opt/keycloak/themes/softhouse")
        )
        .WithPortBinding(8080, true)
        .WithPortBinding(9000, true)
        .WithWaitStrategy(
            Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(request =>
                    request.ForPort(9000).ForPath("/health/ready")
                )
        )
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:8.12-alpine").Build();

    private readonly ServiceProvider _services = new ServiceCollection()
        .AddHttpClient()
        .BuildServiceProvider();

    /// <summary>For asking Keycloak directly, past the web.</summary>
    public HttpClient Http { get; } = new();

    /// <summary>What Operations opens accounts with, on this Keycloak.</summary>
    public KeycloakAccounts Accounts =>
        new(
            _services.GetRequiredService<IHttpClientFactory>(),
            Options.Create(
                new AccountsSettings { Authority = Authority, ClientSecret = AccountsClientSecret }
            )
        );

    public string Authority =>
        $"http://localhost:{_keycloak.GetMappedPublicPort(8080)}/realms/softhouse";

    public string Redis => _redis.GetConnectionString();

    public Task InitializeAsync() => Task.WhenAll(_keycloak.StartAsync(), _redis.StartAsync());

    public async Task DisposeAsync()
    {
        Http.Dispose();
        await _services.DisposeAsync();
        await _keycloak.DisposeAsync();
        await _redis.DisposeAsync();
    }

    private static string FileOf(string path) =>
        Path.Combine(AppContext.BaseDirectory, "keycloak", path);
}

[CollectionDefinition(Name)]
public sealed class LoginCollection : ICollectionFixture<LoginInfrastructure>
{
    public const string Name = "login";
}
