using Marten;
using Microsoft.Extensions.Options;
using SoftHouse.Hosting.Database;
using SoftHouse.People;
using SoftHouse.People.Application.OpenFirstOrganization;
using SoftHouse.People.Application.Port;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.DbMigrator;

/// <summary>
/// Run once by hand on a new installation, after the migrator: without it nobody could sign in, because people are added
/// by an administrator. On an installation in use it changes nothing.
/// </summary>
public static class FirstOrganizationCommand
{
    public const string Name = "first-organization";

    public const string Usage =
        $"Usage: SoftHouse.DbMigrator {Name} --{OrganizationKey} <name> --{AdminNameKey} <name> --{AdminEmailKey} <e-mail>";

    private const string OrganizationKey = "organization-name";
    private const string AdminNameKey = "admin-name";
    private const string AdminEmailKey = "admin-email";

    /// <param name="args">Without the name of the command.</param>
    /// <param name="output">Gets the password, so not a logger: logs are kept and sent on.</param>
    /// <param name="error">Why it failed.</param>
    /// <returns>The exit code: 0 also when there was nothing to do.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error)
    {
        using var host = await MigrationHost.BuildAsync(MigrationTarget.Operations, args, builder =>
        {
            builder.Services.AddPeopleModule();
            // Also on a laptop: this command checks the schema and never changes it.
            builder.Configuration[DatabaseStartup.ApplyChangesKey] = "false";
        });
        if (host is null)
            return 1;

        var configuration = host.Services.GetRequiredService<IConfiguration>();
        var (organization, adminName, adminEmail) = (
            configuration[OrganizationKey],
            configuration[AdminNameKey],
            configuration[AdminEmailKey]
        );
        if (organization is null || adminName is null || adminEmail is null)
        {
            await error.WriteLineAsync(Usage);
            return 1;
        }

        try
        {
            await host.Services.PrepareDatabaseAsync();
            var opened = await FirstOrganization.OpenAsync(
                host.Services.GetRequiredService<IDocumentStore>(),
                host.Services.GetRequiredService<IAccounts>(),
                organization,
                adminName,
                adminEmail,
                CancellationToken.None
            );
            await output.WriteLineAsync(Describe(opened));
            return 0;
        }
        catch (ValidationException exception)
        {
            await error.WriteLineAsync(string.Join(Environment.NewLine, exception.Errors));
        }
        catch (OptionsValidationException exception)
        {
            await error.WriteLineAsync(exception.Message);
        }
        catch (Exception exception)
            when (exception
                    is AccountRefusedException
                        or HttpRequestException
                        or TaskCanceledException
            )
        {
            await error.WriteLineAsync(
                $"""
                The account of the administrator could not be opened: {exception.Message}
                The organization is in the database. Correct the cause and run the same command again, also with another e-mail.
                """
            );
        }
        catch (Exception exception)
        {
            host.Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger($"SoftHouse.DbMigrator.{Name}")
                .LogCritical(exception, "The first organization was not opened");
        }
        return 1;
    }

    private static string Describe(FirstAdministrator? opened) =>
        opened switch
        {
            null => "There is an organization already. Nothing was changed.",
            { Password: { } password } => $"""
                {opened.Organization.Name} is ready. Its administrator signs in with:

                  E-mail:    {opened.Person.Email}
                  Password:  {password.Password}

                The password is not shown again. They choose their own when they sign in.
                """,
            _ => $"""
                {opened.Organization.Name} is in the database. This system does not manage the accounts
                (Accounts:ClientSecret is empty), so open one for {opened.Person.Email} at the identity provider.
                Its tokens have to say:

                  sub:   {opened.Person.Id}
                  org:   {opened.Organization.Id}
                  role:  {string.Join(", ", opened.Person.Roles)}
                """,
        };
}
