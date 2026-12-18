using System.Security.Claims;
using SoftHouse.ApiClient.Operations.Models;

namespace SoftHouse.Web.Common;

/// <summary>
/// The signed-in person and what the pages offer them. Only for what is shown: the API checks every call by itself.
/// </summary>
public sealed record Person(Guid Id, string Name, IReadOnlyList<string> Roles)
{
    private const string Sales = "Sales";
    private const string SalesManager = "SalesManager";
    private const string ProjectManager = "ProjectManager";
    private const string Developer = "Developer";

    public bool SellsDeals => Roles.Contains(Sales) || Roles.Contains(SalesManager);

    public bool BooksHours => Roles.Contains(Developer) || ApprovesHours;

    public bool ApprovesHours => Roles.Contains(ProjectManager);

    public bool SeesBudgets => Roles.Contains(ProjectManager) || Roles.Contains(SalesManager);

    public bool SeesHours => Roles.Contains(ProjectManager);

    public bool SeesFunnel => Roles.Contains(SalesManager);

    public string RoleNames => string.Join(", ", Roles.Select(Format.Words));

    public bool CanChangeDealOf(Guid? salespersonId) =>
        Roles.Contains(SalesManager) || (SellsDeals && salespersonId == Id);

    /// <summary>Somebody else, to ask the same questions about them.</summary>
    public static Person Of(OrganizationMember member) =>
        new(member.Id ?? Guid.Empty, member.DisplayName ?? "", member.Roles ?? []);

    public static Person From(ClaimsPrincipal user) =>
        new(
            Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id
                : Guid.Empty,
            user.Identity?.Name ?? "",
            [.. user.FindAll(ClaimTypes.Role).Select(claim => claim.Value)]
        );
}
