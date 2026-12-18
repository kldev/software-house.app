using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;

namespace SoftHouse.Sales.Application.OpenOpportunity;

public static class OpenOpportunityHandler
{
    public const string ClientRequiredMessage = "Client is required.";
    public const string ServiceKindMessage = "Service kind must be one of the known values.";

    public static async Task<OpportunityOpened> HandleAsync(
        OpenOpportunity command,
        IDocumentSession session,
        IClientSnapshots clients,
        IClock clock,
        CancellationToken ct
    )
    {
        var organizationId = OrganizationId.From(command.OrganizationId);
        var (serviceKind, value, currency) = CheckValues(command);
        var client = await SalesAccess.ClientAsync(clients, command.ClientId, organizationId, ct);

        var @event = new OpportunityOpened(
            OpportunityId.New().Value,
            organizationId.Value,
            client,
            command.Actor.User,
            serviceKind,
            value.Amount,
            currency.Code,
            command.PlannedStart,
            clock.UtcNow
        );
        session.Events.StartStream<Opportunity>(@event.OpportunityId, @event);
        return @event;
    }

    private static (ServiceKind ServiceKind, EstimatedValue Value, Currency Currency) CheckValues(
        OpenOpportunity command
    )
    {
        var errors = new Errors();
        errors.Require(command.ClientId != Guid.Empty, ClientRequiredMessage);
        var serviceKind = command.ServiceKind.GetValueOrDefault();
        errors.Require(Enum.IsDefined(serviceKind), ServiceKindMessage);
        var value = errors.Take(EstimatedValue.TryCreate(command.EstimatedValue));
        var currency = errors.Take(Currency.TryCreate(command.Currency));
        errors.ThrowIfAny();
        return (serviceKind, value, currency);
    }
}
