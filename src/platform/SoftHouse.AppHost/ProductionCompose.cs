using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources;
using Aspire.Hosting.Docker.Resources.ComposeNodes;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;

namespace SoftHouse.AppHost;

/// <summary>
/// What `aspire publish` adds to the generated compose file, because a development run does not need it: health checks
/// and starting in their order, restarts, volumes for the broker and the web's keys, and only the gateway and the web reachable from outside.
/// Nothing here changes `aspire run`.
/// </summary>
internal static class ProductionCompose
{
    private const int HostPort = 8080;
    private const string DatabasesScript = "create-databases.sh";
    private const string GatewayAddress = "GATEWAY_ADDRESS";
    private const string WebAddress = "WEB_ADDRESS";
    private const string TrustedProxies = "WEB_TRUSTED_PROXIES";

    public static void AddProductionCompose(this IDistributedApplicationBuilder builder)
    {
        var script = Path.GetFullPath(
            $"../../../infrastructure/postgres/{DatabasesScript}",
            builder.AppHostDirectory
        );
        builder
            .AddDockerComposeEnvironment("production")
            // It shows logs and traces to whoever opens it. A deployment sends them to its own collector instead.
            .WithDashboard(false)
            .ConfigureComposeFile(file => Configure(file, File.ReadAllText(script)))
            .ConfigureEnvFile(Configure);
    }

    /// <summary>
    /// The image comes from this Dockerfile in the root: there Wolverine's code is generated in the build. The published
    /// container does not take over the project's arguments, so they are given again.
    /// </summary>
    public static IResourceBuilder<DotnetProjectResource> PublishFrom(
        this IResourceBuilder<DotnetProjectResource> project,
        string dockerfile,
        params string[] args
    ) =>
        project.PublishAsDockerFile(container =>
            container.WithDockerfile("../../..", dockerfile).WithArgs(args)
        );

    private static void Configure(ComposeFile file, string databasesScript)
    {
        // Not "softhouse": that is the local stack of infrastructure/docker-compose.yml.
        file.Name = "softhouse-production";

        // Over TCP: while the image initializes an empty volume, its temporary server answers only on the socket.
        file.Services["postgres"].Healthcheck = Every5Seconds(
            "pg_isready",
            "-h",
            "127.0.0.1",
            "-U",
            "postgres"
        );

        var rabbitMq = file.Services["rabbitmq"];
        rabbitMq.Healthcheck = Every5Seconds("rabbitmq-diagnostics", "-q", "check_local_alarms");
        // The node name is the data directory's name: fixed, so the volume survives a new container.
        rabbitMq.Hostname = "rabbitmq";
        rabbitMq.AddVolume(
            new Volume
            {
                Name = "rabbitmq-data",
                Type = "volume",
                Source = "rabbitmq-data",
                Target = "/var/lib/rabbitmq",
            }
        );
        file.AddVolume(new Volume { Name = "rabbitmq-data", Driver = "local" });

        // The password is in the variable redis-cli reads, not among the arguments.
        var redis = file.Services["redis"];
        redis.Environment["REDISCLI_AUTH"] = "${REDIS_PASSWORD}";
        redis.Healthcheck = Every5Seconds("redis-cli", "ping");

        // The keys that protect the sessions: in a new container without them everybody is signed out.
        file.Services["web"]
            .AddVolume(
                new Volume
                {
                    Name = "web-keys",
                    Type = "volume",
                    Source = "web-keys",
                    Target = "/home/app/.aspnet/DataProtection-Keys",
                }
            );
        file.AddVolume(new Volume { Name = "web-keys", Driver = "local" });

        // Inside the file instead of next to it: the server needs nothing but the compose file and its .env.
        var init = file.Services["postgres-init"];
        init.Volumes.Clear();
        file.AddConfig(
            new Config { Name = DatabasesScript, Content = databasesScript.Replace("$", "$$") }
        );
        init.AddConfig(
            new ConfigReference { Source = DatabasesScript, Target = $"/init/{DatabasesScript}" }
        );

        foreach (var host in new[] { "sales-api", "operations-api", "gateway", "web" })
            file.Services[host].Healthcheck = Ready();
        // With a default here: an empty address would open the port on every interface.
        file.Services["gateway"].Ports = [$"${{{GatewayAddress}:-127.0.0.1:8080}}:{HostPort}"];
        file.Services["web"].Ports = [$"${{{WebAddress}:-127.0.0.1:8081}}:{HostPort}"];

        // A proxy on the server reaches the web through Docker's own network, so that is where its requests come from.
        file.Services["web"].Environment["Web__TrustedProxies"] =
            $"${{{TrustedProxies}:-172.16.0.0/12,192.168.0.0/16}}";
        // Aspire switches this on, and then the headers of anybody are believed.
        file.Services["web"].Environment["ASPNETCORE_FORWARDEDHEADERS_ENABLED"] = "false";

        foreach (var service in file.Services.Values)
        {
            var runsOnce = file.Services.Values.Any(other =>
                other.DependsOn.TryGetValue(service.Name, out var dependency)
                && dependency.Condition == "service_completed_successfully"
            );
            service.Restart = runsOnce ? "no" : "unless-stopped";
            foreach (var (name, dependency) in service.DependsOn)
                if (
                    dependency.Condition == "service_started"
                    && file.Services[name].Healthcheck is not null
                )
                    dependency.Condition = "service_healthy";
        }
    }

    private static void Configure(IDictionary<string, CapturedEnvironmentVariable> env)
    {
        // The script is in the compose file.
        env.Remove("POSTGRES_INIT_BINDMOUNT_0");
        env["LOGIN_AUTHORITY"].Description =
            "The identity provider, e.g. https://login.example.com/realms/softhouse; docs/login.md says what it must send";
        env["WEB_CLIENT_SECRET"].Description =
            "The secret of the client softhouse-web at the identity provider";
        env["ACCOUNTS_CLIENT_SECRET"].Description =
            "The secret of the client softhouse-accounts in Keycloak. Empty: the system opens no accounts, as with another provider";
        env[GatewayAddress] = new CapturedEnvironmentVariable
        {
            Name = GatewayAddress,
            Description =
                "Where the gateway listens, 127.0.0.1:8080 when empty. Plain HTTP: keep it behind a proxy that ends TLS",
        };
        env[WebAddress] = new CapturedEnvironmentVariable
        {
            Name = WebAddress,
            Description = "Where the web listens, 127.0.0.1:8081 when empty. Plain HTTP as well",
        };
        env[TrustedProxies] = new CapturedEnvironmentVariable
        {
            Name = TrustedProxies,
            Description =
                "Networks whose X-Forwarded-Proto the web believes, Docker's own when empty. The proxy has to send it",
        };
    }

    private static Healthcheck Every5Seconds(params string[] command) =>
        new()
        {
            Test = ["CMD", .. command],
            Interval = "5s",
            Timeout = "5s",
            Retries = 10,
            StartPeriod = "30s",
        };

    /// <summary>/health/ready through bash, because the aspnet image has no curl.</summary>
    private static Healthcheck Ready() =>
        Every5Seconds(
            "bash",
            "-c",
            $"exec 3<>/dev/tcp/127.0.0.1/{HostPort} && printf 'GET /health/ready HTTP/1.0\\r\\nHost: localhost\\r\\n\\r\\n' >&3 && head -n 1 <&3 | grep -q ' 200 '"
        );
}
