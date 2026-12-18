using NSubstitute;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Domain.Tests.SharedKernel;

public sealed class OrganizationAccessTests
{
    private static readonly OrganizationId Ours = OrganizationId.New();
    private static readonly OrganizationId Theirs = OrganizationId.New();

    private sealed record Thing(OrganizationId OrganizationId) : IOrganizationDomain;

    [Fact]
    public void Our_own_thing_is_returned()
    {
        var thing = new Thing(Ours);

        Assert.Same(thing, OrganizationAccess.Found(thing, Ours, "Thing", Guid.NewGuid()));
    }

    [Fact]
    public void Another_organizations_thing_is_refused_exactly_like_a_missing_one()
    {
        var id = Guid.NewGuid();

        var missing = Assert.Throws<NotFoundException>(() =>
            OrganizationAccess.Found<Thing>(null, Ours, "Thing", id)
        );
        var foreign = Assert.Throws<NotFoundException>(() =>
            OrganizationAccess.Found(new Thing(Theirs), Ours, "Thing", id)
        );

        Assert.Equal($"Thing {id} was not found.", missing.Message);
        Assert.Equal(missing.Message, foreign.Message);
    }

    [Fact]
    public async Task A_person_of_our_organization_is_returned()
    {
        var person = Person();

        Assert.Same(
            person,
            await OrganizationAccess.UserAsync(
                UsersWith(person, Ours),
                person.Id,
                Ours,
                CancellationToken.None
            )
        );
    }

    [Fact]
    public async Task A_person_of_another_organization_is_not_found()
    {
        var person = Person();

        var thrown = await Assert.ThrowsAsync<NotFoundException>(() =>
            OrganizationAccess.UserAsync(
                UsersWith(person, Theirs),
                person.Id,
                Ours,
                CancellationToken.None
            )
        );

        Assert.Equal($"User {person.Id} was not found.", thrown.Message);
    }

    [Fact]
    public async Task A_blocked_person_is_refused()
    {
        var person = Person() with { IsBlocked = true };

        var thrown = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            OrganizationAccess.UserAsync(
                UsersWith(person, Ours),
                person.Id,
                Ours,
                CancellationToken.None
            )
        );

        Assert.Equal(OrganizationAccess.BlockedMessage, thrown.Message);
    }

    private static UserSnapshot Person() =>
        new(Guid.NewGuid(), "Test Person", "person@example.com", [Roles.Sales]);

    /// <summary>Answers like the real catalogue: without an organization it knows everybody.</summary>
    private static IUserSnapshotRepository UsersWith(
        UserSnapshot person,
        OrganizationId organizationId
    )
    {
        var users = Substitute.For<IUserSnapshotRepository>();
        users.GetUserAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);
        users
            .GetUserAsync(person.Id, Arg.Any<OrganizationId>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<OrganizationId>() == organizationId ? person : null);
        return users;
    }
}
