using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SoftHouse.People.Application.AddPerson;
using SoftHouse.People.Application.RegisterOrganization;
using SoftHouse.People.Documents;
using SoftHouse.Seed.Users;
using Wolverine;

namespace SoftHouse.Operations.Seed;

public static class SetupDemoPeople
{
    /// <summary>After Wolverine, because hosted services start in this order and the import sends commands.</summary>
    public static void AddDemoPeopleImport(
        this IServiceCollection services,
        IConfigurationManager configuration
    )
    {
        services.AddDemoUsersSettings(configuration);
        services.AddHostedService<DemoPeopleImport>();
    }
}

/// <summary>
/// The organizations and people of <c>demo-users.json</c>, added when the host starts and before it answers requests. Only
/// those who are missing: what was changed in the database stays.
/// </summary>
internal sealed class DemoPeopleImport(
    IServiceScopeFactory scopes,
    IOptions<DemoUsersSettings> settings
) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var session = scope.ServiceProvider.GetRequiredService<IQuerySession>();

        foreach (var organization in settings.Value.Organizations)
            if (await session.LoadAsync<Organization>(organization.Id, cancellationToken) is null)
                await bus.InvokeAsync(
                    new RegisterOrganization(organization.Id, organization.Name),
                    cancellationToken
                );

        foreach (var user in settings.Value.Users)
            if (await session.LoadAsync<Person>(user.Id, cancellationToken) is null)
                await bus.InvokeAsync(
                    new AddPerson(
                        user.Id,
                        user.OrganizationId,
                        user.DisplayName,
                        user.Email,
                        user.Roles,
                        OpenAccount: false
                    ),
                    cancellationToken
                );
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
