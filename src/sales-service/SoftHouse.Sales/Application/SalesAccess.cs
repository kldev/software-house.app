using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Documents;
using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application;

/// <summary>What several handlers of Sales ask before they change anything. It reads and refuses, never writes.</summary>
public static class SalesAccess
{
    public const string NotYoursMessage =
        "Only the salesperson of this opportunity or a sales manager can change it.";

    public const string ClosedMessage =
        "The opportunity is closed; nothing about it can change any more.";

    /// <summary>The first line of a handler that changes an opportunity: the actor's, and still open.</summary>
    /// <exception cref="BusinessRuleException">It is already won or lost.</exception>
    /// <inheritdoc cref="OpportunityOfActor"/>
    public static Opportunity OpportunityToChange(
        Opportunity? opportunity,
        Guid opportunityId,
        Guid organizationId,
        SalesActor actor
    )
    {
        var found = OpportunityOfActor(opportunity, opportunityId, organizationId, actor);
        return found.Stage.IsOpen() ? found : throw new BusinessRuleException(ClosedMessage);
    }

    /// <summary>The same for the few things possible on a closed opportunity too.</summary>
    /// <exception cref="NotFoundException">It does not exist or is another organization's.</exception>
    /// <exception cref="ForbiddenException">It is led by somebody else and the caller is not a manager.</exception>
    public static Opportunity OpportunityOfActor(
        Opportunity? opportunity,
        Guid opportunityId,
        Guid organizationId,
        SalesActor actor
    )
    {
        var found = OrganizationAccess.Found(
            opportunity,
            OrganizationId.From(organizationId),
            "Opportunity",
            opportunityId
        );
        if (!actor.IsManager && found.Opening.Salesperson.Id != actor.User.Id)
            throw new ForbiddenException(NotYoursMessage);
        return found;
    }

    /// <summary>The client with this id, as it is now.</summary>
    /// <exception cref="NotFoundException">There is no such client in this organization.</exception>
    public static async Task<ClientSnapshot> ClientAsync(
        IClientSnapshots clients,
        Guid clientId,
        OrganizationId organizationId,
        CancellationToken ct
    ) =>
        await clients.GetClientAsync(clientId, organizationId, ct)
        ?? throw new NotFoundException("Client", clientId);

    /// <summary>The contact person with this id at this client.</summary>
    /// <exception cref="NotFoundException">
    /// There is no such person, or they are at another client or in another organization.
    /// </exception>
    public static async Task<ClientContact> ContactAsync(
        IDocumentSession session,
        Guid contactId,
        Guid clientId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var contact = await session.LoadAsync<ClientContact>(contactId, ct);
        return
            contact is not null
            && contact.ClientId == clientId
            && contact.OrganizationId == organizationId.Value
            ? contact
            : throw new NotFoundException("Contact person", contactId);
    }
}
