using Marten;
using Marten.Exceptions;
using SoftHouse.Sales.Application.Port;
using SoftHouse.SharedKernel.Tenant;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.Sales.Application.ChangeClientContact;

public static class ChangeClientContactHandler
{
    /// <summary>Removed between the read and the write: run once more, it answers that there is no such person.</summary>
    public static void Configure(HandlerChain chain) =>
        chain.OnException<NonExistentDocumentException>().RetryOnce();

    public static async Task<ContactPerson> HandleAsync(
        ChangeClientContact command,
        IDocumentSession session,
        CancellationToken ct
    )
    {
        var contact = await SalesAccess.ContactAsync(
            session,
            command.ContactId,
            command.ClientId,
            OrganizationId.From(command.OrganizationId),
            ct
        );
        var values = ContactValues.Create(command.Name, command.Email, command.Phone);

        // Not Store: that would bring back a person removed at the same moment.
        session.Update(
            contact with
            {
                Name = values.Name,
                Email = values.Email,
                Phone = values.Phone,
            }
        );
        return new ContactPerson(contact.Id, values.Name, values.Email, values.Phone);
    }
}
