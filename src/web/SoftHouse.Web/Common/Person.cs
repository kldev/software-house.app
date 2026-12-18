using System.Security.Claims;
using SoftHouse.ApiClient.Operations.Models;
using SoftHouse.Web.Session;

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
    public const string OrganizationAdmin = "OrganizationAdmin";

    /// <summary>The roles an administrator can give, and what each is for.</summary>
    public static readonly IReadOnlyList<(string Role, string Allows)> KnownRoles =
    [
        (Sales, "sells, and changes only their own opportunities"),
        (SalesManager, "everybody's opportunities, the funnel and budgets"),
        (ProjectManager, "runs projects and approves hours"),
        (Developer, "books hours on their projects"),
        (OrganizationAdmin, "adds people and gives roles"),
    ];

    public bool SellsDeals => Roles.Contains(Sales) || Roles.Contains(SalesManager);

    public bool BooksHours => Roles.Contains(Developer) || ApprovesHours;

    public bool ApprovesHours => Roles.Contains(ProjectManager);

    public bool SeesBudgets => Roles.Contains(ProjectManager) || Roles.Contains(SalesManager);

    public bool SeesHours => Roles.Contains(ProjectManager);

    public bool SeesFunnel => Roles.Contains(SalesManager);

    public bool ManagesPeople => Roles.Contains(OrganizationAdmin);

    public string RoleNames => string.Join(", ", Roles.Select(Format.Words));

    public bool CanChangeDealOf(Guid? salespersonId) =>
        Roles.Contains(SalesManager) || (SellsDeals && salespersonId == Id);

    /// <summary>Somebody else, to ask the same questions about them.</summary>
    public static Person Of(OrganizationMember member) =>
        new(member.Id ?? Guid.Empty, member.DisplayName ?? "", member.Roles ?? []);

    public static Person From(ClaimsPrincipal user) =>
        new(
            Guid.TryParse(user.FindFirstValue(SessionClaims.UserId), out var id) ? id : Guid.Empty,
            user.Identity?.Name ?? "",
            // Keycloak gives every account some roles of its own, which mean nothing here.
            [
                .. user.FindAll(SessionClaims.Role)
                    .Select(claim => claim.Value)
                    .Where(role => KnownRoles.Any(known => known.Role == role)),
            ]
        );
}
