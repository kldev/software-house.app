using System.Text.Json;
using System.Text.RegularExpressions;
using Npgsql;
using SoftHouse.DbMigrator;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Security;
using Testcontainers.PostgreSql;

namespace SoftHouse.IntegrationTests.Login;

/// <summary>The command of a new installation, on a real PostgreSQL and the real Keycloak.</summary>
[Collection(LoginCollection.Name)]
public sealed partial class FirstOrganizationTests(LoginInfrastructure infrastructure)
    : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task The_administrator_can_sign_in_and_a_second_run_changes_nothing()
    {
        await MigrateAsync();
        var email = NewEmail();

        var (code, output, _) = await RunAsync("First House", email);

        Assert.Equal(0, code);
        var password = Password().Match(output).Groups[1].Value;
        // Right, but it only lets them choose their own.
        Assert.Contains("not fully set up", await SignInAsync(email, password));
        var person = Assert.Single(await PeopleAsync());
        Assert.Equal((email, "Ready"), (person.Email, person.Account));
        Assert.Equal([Roles.OrganizationAdmin], person.Roles);

        (code, output, _) = await RunAsync("Second House", NewEmail());

        Assert.Equal(0, code);
        Assert.Contains("Nothing was changed", output);
        Assert.Equal(["First House"], await OrganizationsAsync());
        Assert.Equal(email, Assert.Single(await PeopleAsync()).Email);
        Assert.Contains("not fully set up", await SignInAsync(email, password));
    }

    [Theory]
    [InlineData("http://localhost:1/realms/softhouse", "bob@example.com")]
    [InlineData(null, "mia.manager@example.com")]
    public async Task After_a_failure_it_is_run_again_also_with_other_values(
        string? authority,
        string firstEmail
    )
    {
        await MigrateAsync();

        var (code, output, error) = await RunAsync("Frist House", firstEmail, authority);

        Assert.Equal(1, code);
        Assert.Empty(output);
        Assert.Contains("run the same command again", error);

        var email = NewEmail();
        (code, output, _) = await RunAsync("First House", email);

        Assert.Equal(0, code);
        Assert.Contains(
            "not fully set up",
            await SignInAsync(email, Password().Match(output).Groups[1].Value)
        );
        Assert.Equal(["First House"], await OrganizationsAsync());
        var person = Assert.Single(await PeopleAsync());
        Assert.Equal((email, "Ready"), (person.Email, person.Account));
    }

    [Fact]
    public async Task Without_a_secret_it_says_what_the_tokens_need()
    {
        await MigrateAsync();

        var (code, output, _) = await RunAsync("First House", NewEmail(), secret: "");

        Assert.Equal(0, code);
        var person = Assert.Single(await PeopleAsync());
        Assert.Equal("External", person.Account);
        Assert.Contains($"sub:   {person.Id}", output);
        Assert.Contains($"org:   {person.OrganizationId}", output);
        Assert.Contains(
            "Nothing was changed",
            (await RunAsync("First House", NewEmail(), secret: "")).Output
        );
    }

    [Fact]
    public async Task Wrong_values_and_an_unprepared_database_change_nothing()
    {
        var unprepared = await RunAsync("First House", NewEmail());
        Assert.Equal((1, ""), (unprepared.Code, unprepared.Output));

        await MigrateAsync();
        var (code, _, error) = await RunAsync("First House", "nobody");
        Assert.Equal(1, code);
        Assert.Contains(EmailAddress.InvalidMessage, error);

        (code, _, error) = await RunAsync(Settings(null, null));
        Assert.Equal(1, code);
        Assert.Contains(FirstOrganizationCommand.Usage, error);
        Assert.Empty(await OrganizationsAsync());
        Assert.Empty(await PeopleAsync());
    }

    private async Task MigrateAsync() =>
        Assert.Equal(
            0,
            await Migrator.RunAsync([
                "--target",
                "operations",
                $"--ConnectionStrings:Operations={_postgres.GetConnectionString()}",
            ])
        );

    private Task<(int Code, string Output, string Error)> RunAsync(
        string organization,
        string email,
        string? authority = null,
        string? secret = null
    ) =>
        RunAsync([
            "--organization-name",
            organization,
            "--admin-name",
            "Ann Example",
            "--admin-email",
            email,
            .. Settings(authority, secret),
        ]);

    private static async Task<(int Code, string Output, string Error)> RunAsync(string[] args)
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var code = await FirstOrganizationCommand.RunAsync(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private string[] Settings(string? authority, string? secret) =>
        [
            $"--ConnectionStrings:Operations={_postgres.GetConnectionString()}",
            $"--Jwt:Authority={authority ?? infrastructure.Authority}",
            $"--Accounts:ClientSecret={secret ?? LoginInfrastructure.AccountsClientSecret}",
        ];

    private async Task<string> SignInAsync(string email, string password)
    {
        var response = await infrastructure.Http.PostAsync(
            $"{infrastructure.Authority}/protocol/openid-connect/token",
            new FormUrlEncodedContent([
                new("grant_type", "password"),
                new("client_id", "softhouse-cli"),
                new("username", email),
                new("password", password),
            ])
        );
        return await response.Content.ReadAsStringAsync();
    }

    private async Task<List<string>> OrganizationsAsync() =>
        [
            .. (await DocumentsAsync("mt_doc_organization")).Select(document =>
                document.GetProperty("Name").GetString()!
            ),
        ];

    private async Task<List<Saved>> PeopleAsync() =>
        [
            .. (await DocumentsAsync("mt_doc_person")).Select(document => new Saved(
                document.GetProperty("Id").GetGuid(),
                document.GetProperty("OrganizationId").GetGuid(),
                document.GetProperty("Email").GetString()!,
                AccountOf(document.GetProperty("Account")),
                [
                    .. document
                        .GetProperty("Roles")
                        .EnumerateArray()
                        .Select(role => role.GetString()!),
                ]
            )),
        ];

    private static string AccountOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number
            ? ((People.Documents.AccountState)value.GetInt32()).ToString()
            : value.GetString()!;

    private async Task<List<JsonElement>> DocumentsAsync(string table)
    {
        await using var dataSource = NpgsqlDataSource.Create(_postgres.GetConnectionString());
        await using var command = dataSource.CreateCommand(
            $"select data::text from people.{table}"
        );
        await using var reader = await command.ExecuteReaderAsync();
        var documents = new List<JsonElement>();
        while (await reader.ReadAsync())
            documents.Add(JsonSerializer.Deserialize<JsonElement>(reader.GetString(0)));
        return documents;
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    [GeneratedRegex(@"Password:\s+(\S{16})\s")]
    private static partial Regex Password();

    private sealed record Saved(
        Guid Id,
        Guid OrganizationId,
        string Email,
        string Account,
        string[] Roles
    );
}
