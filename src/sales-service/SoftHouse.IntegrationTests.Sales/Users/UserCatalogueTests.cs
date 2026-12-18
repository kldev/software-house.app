using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SoftHouse.Seed.Users;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.IntegrationTests.Sales.Users;

/// <summary>The catalogue the seed of Sales reads from the real demo-users.json. No database.</summary>
public sealed class UserCatalogueTests
{
    private static readonly Guid Sam = Guid.Parse("0f8b5a52-6c1e-4d7a-9b3e-2a1c5d7e9f01");
    private static readonly Guid DemoHouse = Guid.Parse("5d2e7c10-3b4f-4a86-9c1d-7e0f2a6b8c01");
    private static readonly Guid OtherHouse = Guid.Parse("5d2e7c10-3b4f-4a86-9c1d-7e0f2a6b8c02");

    [Fact]
    public async Task A_member_is_found_in_their_own_organization()
    {
        await using var app = Build();

        var user = await Catalogue(app)
            .GetUserAsync(Sam, OrganizationId.From(DemoHouse), CancellationToken.None);

        Assert.NotNull(user);
        Assert.Equal(new UserRef(Sam, "Sam Seller"), user.ToRef());
        Assert.Equal([Roles.Sales], user.Roles);
    }

    [Fact]
    public async Task Another_organization_does_not_learn_the_person_exists()
    {
        await using var app = Build();

        var fromOther = await Catalogue(app)
            .GetUserAsync(Sam, OrganizationId.From(OtherHouse), CancellationToken.None);
        var anywhere = await Catalogue(app).GetUserAsync(Sam, CancellationToken.None);

        Assert.Null(fromOther);
        Assert.NotNull(anywhere);
    }

    [Fact]
    public async Task An_organization_lists_only_its_own_people_by_name()
    {
        await using var app = Build();

        var users = await Catalogue(app)
            .ListUsersAsync(OrganizationId.From(DemoHouse), CancellationToken.None);

        Assert.Equal(
            [
                "Ada Admin",
                "Dev Builder",
                "Mia Manager",
                "Pat Planner",
                "Sam Seller",
                "Sky Seller",
                "Tess Tester",
            ],
            users.Select(user => user.DisplayName)
        );
    }

    [Fact]
    public async Task Settings_win_over_the_file_and_a_user_without_an_organization_stops_the_start()
    {
        await using var app = Build(
            new() { ["DemoUsers:Users:0:OrganizationId"] = Guid.NewGuid().ToString() }
        );

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() =>
            app.StartAsync()
        );

        Assert.Contains("sam belongs to no organization", exception.Message);
    }

    private static IUserSnapshotRepository Catalogue(WebApplication app) =>
        app.Services.GetRequiredService<IUserSnapshotRepository>();

    private static WebApplication Build(Dictionary<string, string?>? settings = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings ?? []);
        builder.Services.AddUserCatalogue(builder.Configuration);
        return builder.Build();
    }
}
