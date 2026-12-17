namespace SoftHouse.SharedKernel.Exceptions;

/// <summary>The thing belongs to another organization than the caller's - a 403.</summary>
public sealed class OrganizationAccessDeniedException() : Exception(ProblemMessage)
{
    public const string ProblemTitle = "Organization access denied";

    public const string ProblemMessage =
        "You do not have permission to access a resource belonging to another organization.";
}
