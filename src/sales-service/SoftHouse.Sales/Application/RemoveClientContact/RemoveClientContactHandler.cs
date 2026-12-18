using Marten;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application.RemoveClientContact;

public static class RemoveClientContactHandler
{
    /// <summary>
    /// The person is gone for good. Opportunities may still hold the id, which then leads to nobody: they are shown
    /// without a contact person.
    /// </summary>
    public static async Task HandleAsync(
        RemoveClientContact command,
        IDocumentSession session,
        CancellationToken ct
    ) =>
        session.Delete(
            await SalesAccess.ContactAsync(
                session,
                command.ContactId,
                command.ClientId,
                OrganizationId.From(command.OrganizationId),
                ct
            )
        );
}
