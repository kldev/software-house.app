using Marten;
using SoftHouse.Operations.Api.Infrastructure;
using SoftHouse.Sales.Api.Infrastructure;

namespace SoftHouse.DbMigrator;

/// <summary>
/// A host's database: which connection string reaches it and what its store holds - the same description the host
/// runs on (<see cref="SalesStore"/>, <see cref="OperationsStore"/>).
/// </summary>
public sealed record MigrationTarget(
    string Name,
    string ConnectionStringName,
    Action<StoreOptions> ConfigureStore
)
{
    private static readonly MigrationTarget Sales = new("sales", "Sales", SalesStore.Configure);

    public static readonly MigrationTarget Operations = new(
        "operations",
        "Operations",
        OperationsStore.Configure
    );

    private static readonly IReadOnlyList<MigrationTarget> All = [Sales, Operations];

    public const string Usage = $"""
        Usage: SoftHouse.DbMigrator --target sales|operations|all [--dry-run]
        {FirstOrganizationCommand.Usage}
        """;

    /// <summary><c>--target sales</c>, <c>--target=operations</c>, <c>--target all</c>; required, no default.</summary>
    public static IReadOnlyList<MigrationTarget>? From(string[] args)
    {
        var value = args.Select(
                (arg, i) =>
                    arg.StartsWith("--target=", StringComparison.Ordinal)
                        ? arg["--target=".Length..]
                    : arg == "--target" && i + 1 < args.Length ? args[i + 1]
                    : null
            )
            .FirstOrDefault(v => v is not null);

        return value?.ToLowerInvariant() switch
        {
            "sales" => [Sales],
            "operations" => [Operations],
            "all" => All,
            _ => null,
        };
    }
}
