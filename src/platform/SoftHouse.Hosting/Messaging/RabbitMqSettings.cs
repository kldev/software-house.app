using Microsoft.Extensions.Configuration;

namespace SoftHouse.Hosting.Messaging;

/// <summary>
/// Broker coordinates. Read before the host is built (Wolverine needs them in <c>UseWolverine</c>), so they are
/// checked here and fail at startup naming the setting, not as an unparsable amqp uri inside Wolverine.
/// </summary>
public sealed class RabbitMqSettings
{
    public const string SectionName = "RabbitMq";

    public string Host { get; init; } = "";
    public int Port { get; init; } = 5672;
    public string Username { get; init; } = "";
    public string Password { get; init; } = "";

    /// <summary>Must be the same in both hosts: Sales.Api and Operations.Api meet on this vhost.</summary>
    public string VirtualHost { get; init; } = "softhouse";

    public Uri ConnectionUri =>
        new UriBuilder("amqp", Host, Port, Uri.EscapeDataString(VirtualHost))
        {
            UserName = Uri.EscapeDataString(Username),
            Password = Uri.EscapeDataString(Password),
        }.Uri;

    /// <summary>The coordinates without the password, for anything that ends up in a log.</summary>
    public override string ToString() => $"amqp://{Username}@{Host}:{Port}/{VirtualHost}";

    public static RabbitMqSettings FromConfiguration(IConfiguration configuration)
    {
        var settings = configuration.GetSection(SectionName).Get<RabbitMqSettings>()
            ?? new RabbitMqSettings();

        var missing = new[]
        {
            (Name: nameof(Host), settings.Host),
            (Name: nameof(Username), settings.Username),
            (Name: nameof(Password), settings.Password),
        }
            .Where(x => string.IsNullOrWhiteSpace(x.Item2))
            .Select(x => $"{SectionName}:{x.Name}")
            .ToArray();

        return missing.Length == 0
            ? settings
            : throw new InvalidOperationException(
                $"Missing broker settings: {string.Join(", ", missing)}."
            );
    }
}
