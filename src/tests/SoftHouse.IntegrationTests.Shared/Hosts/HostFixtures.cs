namespace SoftHouse.IntegrationTests.Shared.Hosts;

/// <summary>Containers plus one running host, for a test class (<c>IClassFixture&lt;SalesHostFixture&gt;</c>).</summary>
public abstract class HostFixture<THost> : IAsyncLifetime
    where THost : IDisposable, IAsyncDisposable
{
    /// <summary>The broker and the server behind the host, for a test that looks past its API.</summary>
    public TestInfrastructure Infrastructure { get; } = new();

    public THost Host { get; private set; } = default!;

    /// <summary>Testing by default; Production where a test is about what production exposes.</summary>
    protected virtual string Environment => "Testing";

    protected abstract string Database { get; }

    protected abstract THost CreateHost(
        string connectionString,
        TestInfrastructure infrastructure,
        string environment
    );

    public async Task InitializeAsync()
    {
        await Infrastructure.InitializeAsync();
        Host = CreateHost(
            await Infrastructure.CreateDatabaseAsync(Database),
            Infrastructure,
            Environment
        );
    }

    public async Task DisposeAsync()
    {
        await Host.DisposeAsync();
        await Infrastructure.DisposeAsync();
    }
}

public class SalesHostFixture : HostFixture<SalesHost>
{
    protected override string Database => SalesHost.Database;

    protected override SalesHost CreateHost(
        string connectionString,
        TestInfrastructure infrastructure,
        string environment
    ) => new(connectionString, infrastructure, environment);
}

// ReSharper disable once ClassNeverInstantiated.Global - created by xUnit
public sealed class ProductionSalesHostFixture : SalesHostFixture
{
    protected override string Environment => "Production";
}

public class OperationsHostFixture : HostFixture<OperationsHost>
{
    protected override string Database => OperationsHost.Database;

    protected override OperationsHost CreateHost(
        string connectionString,
        TestInfrastructure infrastructure,
        string environment
    ) => new(connectionString, infrastructure, environment, Settings);

    /// <summary>With the demo people, whom the tests put on projects.</summary>
    protected virtual IReadOnlyDictionary<string, string?>? Settings =>
        OperationsHost.WithDemoPeople;
}

// ReSharper disable once ClassNeverInstantiated.Global - created by xUnit
public sealed class ProductionOperationsHostFixture : OperationsHostFixture
{
    protected override string Environment => "Production";

    protected override IReadOnlyDictionary<string, string?>? Settings => null;
}
