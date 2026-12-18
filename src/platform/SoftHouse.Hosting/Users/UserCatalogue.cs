using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Hosting.Users;

public static class SetupUserCatalogue
{
    /// <summary>
    /// The demo users behind <see cref="IUserSnapshotRepository"/>: a host knows the name of a person added to a team
    /// without asking another process.
    /// </summary>
    public static void AddUserCatalogue(
        this IServiceCollection services,
        IConfigurationManager configuration
    )
    {
        services.AddDemoUsersSettings(configuration);
        services.AddSingleton<IUserSnapshotRepository, UserCatalogue>();
    }
}

internal sealed class UserCatalogue(IOptions<DemoUsersSettings> settings) : IUserSnapshotRepository
{
    private readonly Dictionary<Guid, DemoUser> _users = settings.Value.Users.ToDictionary(u =>
        u.Id
    );

    public Task<UserSnapshot?> GetUserAsync(Guid userId, CancellationToken ct) =>
        Task.FromResult(_users.TryGetValue(userId, out var user) ? ToSnapshot(user) : null);

    public Task<UserSnapshot?> GetUserAsync(
        Guid userId,
        OrganizationId organizationId,
        CancellationToken ct
    ) =>
        Task.FromResult(
            _users.TryGetValue(userId, out var user) && user.OrganizationId == organizationId.Value
                ? ToSnapshot(user)
                : null
        );

    public Task<IReadOnlyList<UserSnapshot>> ListUsersAsync(
        OrganizationId organizationId,
        CancellationToken ct
    ) =>
        Task.FromResult<IReadOnlyList<UserSnapshot>>([
            .. _users
                .Values.Where(user => user.OrganizationId == organizationId.Value)
                .OrderBy(user => user.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Select(ToSnapshot),
        ]);

    private static UserSnapshot ToSnapshot(DemoUser user) =>
        new(user.Id, user.DisplayName, user.Email, user.Roles);
}
