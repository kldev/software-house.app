using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Documents;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application.AddClientContact;

public static class AddClientContactHandler
{
    public static async Task<ContactPerson> HandleAsync(
        AddClientContact command,
        IDocumentSession session,
        IClientSnapshots clients,
        CancellationToken ct
    )
    {
        var organizationId = OrganizationId.From(command.OrganizationId);
        var values = ContactValues.Create(command.Name, command.Email, command.Phone);
        var client = await SalesAccess.ClientAsync(clients, command.ClientId, organizationId, ct);

        var contact = new ClientContact(
            Guid.CreateVersion7(),
            organizationId.Value,
            client.Id,
            values.Name,
            values.Email,
            values.Phone
        );
        session.Insert(contact);
        return new ContactPerson(contact.Id, contact.Name, contact.Email, contact.Phone);
    }
}
