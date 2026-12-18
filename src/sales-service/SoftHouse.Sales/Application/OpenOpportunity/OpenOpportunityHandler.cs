using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;

namespace SoftHouse.Sales.Application.OpenOpportunity;

public static class OpenOpportunityHandler
{
    public const string ClientRequiredMessage = "Client is required.";
    public const string ServiceKindMessage = "Service kind must be one of the known values.";
    public const string CurrencyMessage = "Currency must be EUR or PLN.";

    public static async Task<OpportunityOpened> HandleAsync(
        OpenOpportunity command,
        IDocumentSession session,
        IClientSnapshots clients,
        IClock clock,
        CancellationToken ct
    )
    {
        var organizationId = OrganizationId.From(command.OrganizationId);
        var (title, serviceKind, value, currency) = CheckValues(command);
        var client = await SalesAccess.ClientAsync(clients, command.ClientId, organizationId, ct);
        if (command.ContactId is { } contactId)
            await SalesAccess.ContactAsync(session, contactId, client.Id, organizationId, ct);

        var @event = new OpportunityOpened(
            OpportunityId.New().Value,
            organizationId.Value,
            title.Value,
            client.ToRef(),
            command.Actor.User,
            serviceKind,
            value.Amount,
            currency,
            command.PlannedStart,
            clock.UtcNow,
            command.ContactId
        );
        session.Events.StartStream<Opportunity>(@event.OpportunityId, @event);
        return @event;
    }

    private static (
        OpportunityTitle Title,
        ServiceKind ServiceKind,
        EstimatedValue Value,
        Currency Currency
    ) CheckValues(OpenOpportunity command)
    {
        var errors = new Errors();
        var title = errors.Take(OpportunityTitle.TryCreate(command.Title), nameof(command.Title));
        errors.Require(
            command.ClientId != Guid.Empty,
            ClientRequiredMessage,
            nameof(command.ClientId)
        );
        var serviceKind = command.ServiceKind.GetValueOrDefault();
        errors.Require(
            Enum.IsDefined(serviceKind),
            ServiceKindMessage,
            nameof(command.ServiceKind)
        );
        var value = errors.Take(
            EstimatedValue.TryCreate(command.EstimatedValue),
            nameof(command.EstimatedValue)
        );
        var currency = command.Currency.GetValueOrDefault();
        errors.Require(Enum.IsDefined(currency), CurrencyMessage, nameof(command.Currency));
        errors.ThrowIfAny();
        return (title, serviceKind, value, currency);
    }
}
