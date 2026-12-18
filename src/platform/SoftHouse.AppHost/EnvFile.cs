namespace SoftHouse.AppHost;

/// <summary>
/// The passwords of the demo accounts and of Keycloak's administrator come from <c>infrastructure/.env</c> when it is
/// there, so one file decides for Aspire and for the compose stack. Without it the values of
/// <c>appsettings.Development.json</c> stay.
/// </summary>
internal static class EnvFile
{
    private static readonly Dictionary<string, string> Parameters = new()
    {
        ["DemoUserPassword"] = "demo-user-password",
        ["KeycloakAdminPassword"] = "keycloak-admin-password",
    };

    public static void UsePasswordsFromEnvFile(this IDistributedApplicationBuilder builder)
    {
        var file = Path.GetFullPath("../../../infrastructure/.env", builder.AppHostDirectory);
        if (builder.ExecutionContext.IsPublishMode || !File.Exists(file))
            return;

        foreach (var line in File.ReadLines(file))
            if (
                line.Split('=', 2) is [var name, { Length: > 0 } value]
                && Parameters.TryGetValue(name.Trim(), out var parameter)
            )
                builder.Configuration[$"Parameters:{parameter}"] = value.Trim();
    }
}
