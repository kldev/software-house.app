using JasperFx;
using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.Sales.Application.RegisterClient;

public static class RegisterClientHandler
{
    public const string NameTakenMessage = "A client with this name already exists.";
    public const string TaxIdTakenMessage = "A client with this tax ID already exists.";
    public const string UnknownIndustryMessage = "Industry is not one of the known values.";

    /// <summary>
    /// Two requests for one name can both pass the check; the unique index then stops the second one. Run once more,
    /// it finds the winner's reservation and answers like any other duplicate.
    /// </summary>
    public static void Configure(HandlerChain chain) =>
        chain.OnException<DocumentAlreadyExistsException>().RetryOnce();

    public static async Task<ClientRegistered> HandleAsync(
        RegisterClient command,
        IDocumentSession session,
        IClientReservations reservations,
        IClock clock,
        CancellationToken ct
    )
    {
        var organizationId = OrganizationId.From(command.OrganizationId);
        var (name, taxId) = CheckValues(command);

        await RequireUniqueAsync(reservations, organizationId, name, taxId, ct);

        var clientId = ClientId.New();
        reservations.Reserve(organizationId, clientId, name, taxId);

        var @event = new ClientRegistered(
            clientId.Value,
            organizationId.Value,
            name.Value,
            taxId?.Value,
            command.Industry,
            command.RegisteredBy,
            clock.UtcNow
        );
        session.Events.StartStream<Client>(clientId.Value, @event);
        return @event;
    }

    private static (ClientName Name, TaxId? TaxId) CheckValues(RegisterClient command)
    {
        var errors = new Errors();
        var name = errors.Take(ClientName.TryCreate(command.Name), nameof(command.Name));
        // A form sends an empty field for "no tax ID".
        var taxId = string.IsNullOrWhiteSpace(command.TaxId)
            ? null
            : errors.Take(TaxId.TryCreate(command.TaxId), nameof(command.TaxId));
        // The JSON reader refuses an unknown name, but lets any number through.
        errors.Require(
            command.Industry is not { } industry || Enum.IsDefined(industry),
            UnknownIndustryMessage,
            nameof(command.Industry)
        );
        errors.ThrowIfAny();
        return (name, taxId);
    }

    private static async Task RequireUniqueAsync(
        IClientReservations reservations,
        OrganizationId organizationId,
        ClientName name,
        TaxId? taxId,
        CancellationToken ct
    )
    {
        var taken = await reservations.FindTakenAsync(organizationId, name, taxId, ct);
        if (taken is { Name: false, TaxId: false })
            return;

        throw new ConflictException(
            string.Join(
                ' ',
                new[]
                {
                    taken.Name ? NameTakenMessage : null,
                    taken.TaxId ? TaxIdTakenMessage : null,
                }.OfType<string>()
            )
        );
    }
}
