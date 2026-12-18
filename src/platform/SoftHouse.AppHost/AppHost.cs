using Aspire.Hosting.Dotnet;
using SoftHouse.AppHost;

// The whole system for development: `aspire run`. An alternative to infrastructure/docker-compose.yml, with its own
// containers, volumes and ports, so both can be up at once.
// The same description makes the production compose file: `aspire publish -o artifacts/production`.
var builder = DistributedApplication.CreateBuilder(args);
builder.AddProductionCompose();

// Infrastructure. The passwords are fixed (appsettings.Development.json): PostgreSQL keeps the one its volume was
// created with, so a password generated per run would lock the next run out.
var postgresPassword = builder.AddParameter("postgres-password", secret: true);
var salesDbPassword = builder.AddParameter("sales-db-password", secret: true);
var operationsDbPassword = builder.AddParameter("operations-db-password", secret: true);
var rabbitMqUser = builder.AddParameter("rabbitmq-user");
var rabbitMqPassword = builder.AddParameter("rabbitmq-password", secret: true);

// One value for all three processes: the gateway signs tokens with it, the hosts check them.
var jwtSigningKey = builder.AddParameter("jwt-signing-key", secret: true);

const string salesDb = "softhouse_sales";
const string salesDbUser = "sales_app";
const string operationsDb = "softhouse_operations";
const string operationsDbUser = "operations_app";

// A fixed port, so a connection saved in a database tool works after every start; not the 5442 of the compose stack.
// The tag first: WithDataVolume picks the data directory by the PostgreSQL version.
var postgres = builder
    .AddPostgres("postgres", password: postgresPassword, port: 7443)
    .WithImageTag("18")
    .WithDataVolume(
        builder.ExecutionContext.IsPublishMode ? "postgres-data" : "softhouse-aspire-postgres"
    );

var rabbitMq = builder
    .AddRabbitMQ("rabbitmq", rabbitMqUser, rabbitMqPassword)
    .WithManagementPlugin();

// The same script as in the compose stack: a database and an owner role per monolith. Not AddDatabase - that would
// give both hosts the superuser.
var databases = builder
    .AddContainer("postgres-init", "postgres", "18")
    .WithBindMount(
        "../../../infrastructure/postgres/create-databases.sh",
        "/init/create-databases.sh",
        isReadOnly: true
    )
    .WithEntrypoint("bash")
    .WithArgs("/init/create-databases.sh")
    .WithEnvironment("PGHOST", postgres.Resource.PrimaryEndpoint.Property(EndpointProperty.Host))
    .WithEnvironment("PGPORT", postgres.Resource.PrimaryEndpoint.Property(EndpointProperty.Port))
    .WithEnvironment("PGUSER", "postgres")
    .WithEnvironment("PGPASSWORD", postgresPassword)
    .WithEnvironment("SALES_DB", salesDb)
    .WithEnvironment("SALES_USER", salesDbUser)
    .WithEnvironment("SALES_PASSWORD", salesDbPassword)
    .WithEnvironment("OPERATIONS_DB", operationsDb)
    .WithEnvironment("OPERATIONS_USER", operationsDbUser)
    .WithEnvironment("OPERATIONS_PASSWORD", operationsDbPassword)
    .WaitFor(postgres);

// Each monolith: its migrator runs to the end, then the host starts on the schema it left.
var salesApi = AddMonolith(
    "sales",
    "../../sales-service/SoftHouse.Sales.Api/SoftHouse.Sales.Api.csproj",
    "ConnectionStrings__Sales",
    ConnectionString(salesDb, salesDbUser, salesDbPassword)
);
var operationsApi = AddMonolith(
    "operations",
    "../../operations-service/SoftHouse.Operations.Api/SoftHouse.Operations.Api.csproj",
    "ConnectionStrings__Operations",
    ConnectionString(operationsDb, operationsDbUser, operationsDbPassword)
);

var gateway = builder
    .AddDotnetProject("gateway", "../../gateway/SoftHouse.Gateway/SoftHouse.Gateway.csproj")
    .WithEnvironment(
        "ReverseProxy__Clusters__sales__Destinations__main__Address",
        salesApi.GetEndpoint("http")
    )
    .WithEnvironment(
        "ReverseProxy__Clusters__operations__Destinations__main__Address",
        operationsApi.GetEndpoint("http")
    )
    .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
    .PublishFrom("Dockerfile.gateway")
    .WithHttpHealthCheck("/health/ready")
    .WithExternalHttpEndpoints()
    .WithUrlForEndpoint("http", url =>
    {
        url.DisplayText = "Scalar";
        url.Url = "/scalar";
    })
    .WaitFor(salesApi)
    .WaitFor(operationsApi);

builder
    .AddDotnetProject("web", "../../web/SoftHouse.Web/SoftHouse.Web.csproj")
    .WithEnvironment("Web__GatewayAddress", gateway.GetEndpoint("http"))
    .PublishFrom("Dockerfile.web")
    .WithHttpHealthCheck("/health/ready")
    .WithExternalHttpEndpoints()
    .WaitFor(gateway);

builder.Build().Run();

IResourceBuilder<DotnetProjectResource> AddMonolith(
    string target,
    string project,
    string migratorConnectionStringKey,
    ReferenceExpression connectionString
)
{
    var migrator = builder
        .AddDotnetProject(
            $"{target}-migrator",
            "../SoftHouse.DbMigrator/SoftHouse.DbMigrator.csproj"
        )
        .WithArgs("--target", target)
        .WithEnvironment(migratorConnectionStringKey, connectionString)
        .PublishFrom("Dockerfile.db-migrator", "--target", target)
        .WaitForCompletion(databases);

    var rabbitMqEndpoint = rabbitMq.Resource.PrimaryEndpoint;
    return builder
        .AddDotnetProject($"{target}-api", project)
        .WithEnvironment("ConnectionStrings__Postgres", connectionString)
        // As in a deployment: the migrator alone changes the schema, the host refuses to start on an old one.
        .WithEnvironment("Database__ApplyChangesOnStartup", "false")
        .WithEnvironment("RabbitMq__Host", rabbitMqEndpoint.Property(EndpointProperty.Host))
        .WithEnvironment("RabbitMq__Port", rabbitMqEndpoint.Property(EndpointProperty.Port))
        .WithEnvironment("RabbitMq__Username", rabbitMqUser)
        .WithEnvironment("RabbitMq__Password", rabbitMqPassword)
        // The broker is this AppHost's own, and Aspire's health check of it signs in to the default vhost.
        .WithEnvironment("RabbitMq__VirtualHost", "/")
        .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
        .PublishFrom($"Dockerfile.{target}-api")
        .WithHttpHealthCheck("/health/ready")
        // Shows a stopped projection in the dashboard; the gateway and a deployment ask only for /health/ready.
        .WithHttpHealthCheck("/health/projections")
        .WaitForCompletion(migrator)
        .WaitFor(rabbitMq);
}

// PostgreSQL takes 100 connections, and the driver's own limit is 100 for every process. With 20 even two instances of
// both hosts, as during a deployment, leave room for the migrators, Wolverine's locks and a database tool.
ReferenceExpression ConnectionString(
    string database,
    string user,
    IResourceBuilder<ParameterResource> password
)
{
    var endpoint = postgres.Resource.PrimaryEndpoint;
    return ReferenceExpression.Create(
        $"Host={endpoint.Property(EndpointProperty.Host)};Port={endpoint.Property(EndpointProperty.Port)};Database={database};Username={user};Password={password};Maximum Pool Size=20"
    );
}
