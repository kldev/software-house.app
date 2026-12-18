namespace SoftHouse.SharedKernel.Security;

/// <summary>The roles an access token carries; a module checks them by these names, never by literals.</summary>
public static class Roles
{
    /// <summary>Opens opportunities and drafts offers; changes only their own opportunities.</summary>
    public const string Sales = "Sales";

    /// <summary>Everything <see cref="Sales"/> can, on anyone's opportunity.</summary>
    public const string SalesManager = "SalesManager";

    /// <summary>Runs projects: team, status, approves timesheets.</summary>
    public const string ProjectManager = "ProjectManager";

    /// <summary>Books hours on the projects they are a member of.</summary>
    public const string Developer = "Developer";

    /// <summary>Adds the people of their organization and changes them. Nothing else comes with it.</summary>
    public const string OrganizationAdmin = "OrganizationAdmin";

    public static readonly IReadOnlyList<string> All =
    [
        Sales,
        SalesManager,
        ProjectManager,
        Developer,
        OrganizationAdmin,
    ];
}
