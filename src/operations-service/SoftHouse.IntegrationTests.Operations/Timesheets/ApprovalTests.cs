using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.Timesheets.Application;
using SoftHouse.Timesheets.Contracts;
using Wolverine;

namespace SoftHouse.IntegrationTests.Operations.Timesheets;

/// <summary>From sending a month to its approval, over HTTP. Each test has a month of its own.</summary>
public sealed class ApprovalTests(OperationsHostFixture fixture) : TimesheetsTestBase(fixture)
{
    [Fact]
    public async Task A_month_is_sent_rejected_corrected_and_approved()
    {
        using var client = Host.CreateClientFor(DemoUsers.Dev);
        using var manager = Host.CreateClientFor(DemoUsers.Pat);
        var project = await StartProjectAsync();
        var entry = await LogAsync(client, project, "2026-01-12", 12);

        var id = await SubmitAsync(client, 1);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PostAsync(client, project, "2026-01-13", 1)).StatusCode
        );
        var row = await WaitingRowAsync(manager, id, 1);
        Assert.Equal("2026-01-01", row.GetProperty("month").GetString());
        var part = Assert.Single(row.GetProperty("projects").EnumerateArray());
        Assert.Equal(12, part.GetProperty("hours").GetDecimal());
        var seen = await manager.GetFromJsonAsync<JsonElement>(
            $"{Path}/to-approve/{id}/projects/{project}"
        );
        Assert.Equal(
            entry,
            Assert.Single(seen.GetProperty("entries").EnumerateArray()).GetProperty("id").GetGuid()
        );

        var rejected = await manager.PostAsJsonAsync(
            $"{Path}/to-approve/{id}/projects/{project}/reject",
            new { submission = 1, reason = "It was 8 hours" }
        );
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        var draft = await manager.GetAsync($"{Path}/to-approve/{id}/projects/{project}");
        Assert.Equal(HttpStatusCode.NotFound, draft.StatusCode);
        var month = await MonthAsync(client, 1);
        Assert.Equal("Rejected", month.GetProperty("status").GetString());
        Assert.Equal(
            "It was 8 hours",
            month.GetProperty("rejection").GetProperty("reason").GetString()
        );

        var changed = await client.PostAsJsonAsync(
            $"{Path}/2026/1/entries/{entry}/change",
            Entry(project, "2026-01-12", 8)
        );
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        await SubmitAsync(client, 1);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await ApproveAsync(manager, id, project, 1)).StatusCode
        );
        Assert.Equal(HttpStatusCode.OK, (await ApproveAsync(manager, id, project, 2)).StatusCode);

        month = await MonthAsync(client, 1);
        Assert.Equal("Approved", month.GetProperty("status").GetString());
        var approval = Assert.Single(month.GetProperty("projects").EnumerateArray());
        Assert.Equal(
            "Pat Planner",
            approval.GetProperty("approvedBy").GetProperty("displayName").GetString()
        );
        await Eventually.AssertAsync(async () =>
            Assert.DoesNotContain(await ToApproveAsync(manager), t => IsOf(t, id))
        );
    }

    [Fact]
    public async Task Only_the_manager_of_the_project_sees_and_decides()
    {
        using var client = Host.CreateClientFor(DemoUsers.Dev);
        using var manager = Host.CreateClientFor(DemoUsers.Pat);
        using var other = Host.CreateClientFor(DemoUsers.Pat with { Id = Guid.NewGuid() });
        var project = await StartProjectAsync();
        await LogAsync(client, project, "2026-02-02", 8);
        var id = await SubmitAsync(client, 2);
        await WaitingRowAsync(manager, id, 1);

        Assert.Empty(await ToApproveAsync(other));
        var read = await other.GetAsync($"{Path}/to-approve/{id}/projects/{project}");
        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await ApproveAsync(other, id, project, 1)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await ApproveAsync(client, id, project, 1)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync($"{Path}/to-approve")).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ApproveAsync(manager, Guid.NewGuid(), project, 1)).StatusCode
        );
        var withoutSubmission = await ApproveAsync(manager, id, project, null);
        Assert.Equal(HttpStatusCode.BadRequest, withoutSubmission.StatusCode);
        Assert.Equal(
            [ApprovalRules.SubmissionRequiredMessage],
            await ErrorsAsync(withoutSubmission)
        );
    }

    [Fact]
    public async Task Projects_approved_at_the_same_moment_complete_the_month()
    {
        using var client = Host.CreateClientFor(DemoUsers.Dev);
        using var manager = Host.CreateClientFor(DemoUsers.Pat);
        Guid[] projects = [await StartProjectAsync(), await StartProjectAsync()];
        foreach (var project in projects)
            await LogAsync(client, project, "2026-03-02", 4);
        var id = await SubmitAsync(client, 3);

        // ReSharper disable once AccessToDisposedClosure - every request is awaited before the client is disposed
        var responses = await Task.WhenAll(projects.Select(p => ApproveAsync(manager, id, p, 1)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal("Approved", (await MonthAsync(client, 3)).GetProperty("status").GetString());
        foreach (var project in projects)
            await UsedAsync(manager, project, 4);
    }

    [Fact]
    public async Task Approved_hours_use_up_the_budget_once_even_of_a_closed_project()
    {
        using var client = Host.CreateClientFor(DemoUsers.Dev);
        using var manager = Host.CreateClientFor(DemoUsers.Pat);
        var project = await StartProjectAsync();
        await LogAsync(client, project, "2026-04-01", 20);
        await LogAsync(client, project, "2026-05-04", 8);
        var april = await SubmitAsync(client, 4);
        var may = await SubmitAsync(client, 5);
        Assert.Equal(
            0,
            (await ProjectAsync(manager, project)).GetProperty("usedHours").GetDecimal()
        );

        (await ApproveAsync(manager, april, project, 1)).EnsureSuccessStatusCode();
        var used = await UsedAsync(manager, project, 20);
        Assert.Equal(7.7m, used.GetProperty("usedPercent").GetDecimal());
        Assert.Equal(3_600, used.GetProperty("usedValue").GetDecimal());

        // The same message again; what comes after it shows that it added nothing.
        await using (var scope = Host.Services.CreateAsyncScope())
            await scope
                .ServiceProvider.GetRequiredService<IMessageBus>()
                .InvokeAsync(
                    new TimesheetApproved(
                        april,
                        1,
                        DemoUsers.Dev.OrganizationId.Value,
                        new UserRef(DemoUsers.Dev.Id, "Dev Builder"),
                        new DateOnly(2026, 4, 1),
                        [new ApprovedHours(project, WorkType.Development, 20)],
                        DateTimeOffset.UtcNow
                    )
                );
        var closed = await manager.PostAsync($"/api/delivery/projects/{project}/close", null);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        (await ApproveAsync(manager, may, project, 1)).EnsureSuccessStatusCode();

        await UsedAsync(manager, project, 28);
        await Eventually.AssertAsync(async () =>
        {
            var list = await manager.GetFromJsonAsync<JsonElement>(
                "/api/delivery/projects?size=200"
            );
            var row = list.GetProperty("content")
                .EnumerateArray()
                .Single(p => p.GetProperty("id").GetGuid() == project);
            Assert.Equal(28, row.GetProperty("usedHours").GetDecimal());
            Assert.Equal(10.8m, row.GetProperty("usedPercent").GetDecimal());
        });
    }

    [Fact]
    public async Task A_corrected_month_changes_the_budgets_by_the_difference()
    {
        using var client = Host.CreateClientFor(DemoUsers.Dev);
        using var manager = Host.CreateClientFor(DemoUsers.Pat);
        var shop = await StartProjectAsync();
        var portal = await StartProjectAsync();
        var kept = await LogAsync(client, shop, "2026-06-01", 8);
        var mistake = await LogAsync(client, portal, "2026-06-02", 4);
        var id = await SubmitAsync(client, 6);
        Assert.Equal(HttpStatusCode.BadRequest, (await CorrectAsync("Too early")).StatusCode);
        await ApproveBothAsync(1);
        await UsedAsync(manager, shop, 8);
        await UsedAsync(manager, portal, 4);

        Assert.Equal(HttpStatusCode.OK, (await CorrectAsync("Not on the portal")).StatusCode);
        var part = $"{Path}/to-approve/{id}/projects/{shop}";
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync(part)).StatusCode);
        var entries = $"{Path}/2026/6/entries";
        (
            await client.PostAsJsonAsync($"{entries}/{kept}/change", Entry(shop, "2026-06-01", 6))
        ).EnsureSuccessStatusCode();
        (await client.PostAsync($"{entries}/{mistake}/remove", null)).EnsureSuccessStatusCode();
        var month = await MonthAsync(client, 6);
        Assert.Equal("Correcting", month.GetProperty("status").GetString());
        Assert.Equal(
            [8m, 4m],
            month
                .GetProperty("correction")
                .GetProperty("approved")
                .EnumerateArray()
                .Select(project => project.GetProperty("hours").GetDecimal())
        );

        await SubmitAsync(client, 6);
        var correction = (await manager.GetFromJsonAsync<JsonElement>(part)).GetProperty(
            "correction"
        );
        Assert.Equal("Not on the portal", correction.GetProperty("reason").GetString());
        Assert.Equal(8, correction.GetProperty("approvedHours").GetDecimal());
        Assert.Equal(8, (await ProjectAsync(manager, shop)).GetProperty("usedHours").GetDecimal());
        await ApproveBothAsync(2);

        await UsedAsync(manager, shop, 6);
        await UsedAsync(manager, portal, 0);
        return;

        // ReSharper disable AccessToDisposedClosure - both run only inside the test
        Task<HttpResponseMessage> CorrectAsync(string reason) =>
            client.PostAsJsonAsync($"{Path}/2026/6/correct", new { reason });

        async Task ApproveBothAsync(int submission)
        {
            foreach (var project in new[] { shop, portal })
                (await ApproveAsync(manager, id, project, submission)).EnsureSuccessStatusCode();
        }
        // ReSharper restore AccessToDisposedClosure
    }

    private static Task<JsonElement> ProjectAsync(HttpClient client, Guid project) =>
        client.GetFromJsonAsync<JsonElement>($"/api/delivery/projects/{project}");

    /// <summary>The project as soon as it has used so many hours.</summary>
    private static async Task<JsonElement> UsedAsync(HttpClient client, Guid id, decimal hours)
    {
        JsonElement project = default;
        await Eventually.AssertAsync(async () =>
        {
            project = await ProjectAsync(client, id);
            Assert.Equal(hours, project.GetProperty("usedHours").GetDecimal());
        });
        return project;
    }

    private static async Task<Guid> SubmitAsync(HttpClient client, int month)
    {
        var response = await client.PostAsync($"{Path}/2026/{month}/submit", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var submitted = await response.Content.ReadFromJsonAsync<JsonElement>();
        return submitted.GetProperty("timesheetId").GetGuid();
    }

    private static Task<HttpResponseMessage> ApproveAsync(
        HttpClient client,
        Guid timesheet,
        Guid project,
        int? submission
    ) =>
        client.PostAsJsonAsync(
            $"{Path}/to-approve/{timesheet}/projects/{project}/approve",
            new { submission }
        );

    private static async Task<IReadOnlyList<JsonElement>> ToApproveAsync(HttpClient client)
    {
        var slice = await client.GetFromJsonAsync<JsonElement>($"{Path}/to-approve?size=200");
        return [.. slice.GetProperty("content").EnumerateArray()];
    }

    private static async Task<JsonElement> WaitingRowAsync(
        HttpClient client,
        Guid id,
        int submission
    )
    {
        JsonElement row = default;
        await Eventually.AssertAsync(async () =>
            row = Assert.Single(await ToApproveAsync(client), t => IsOf(t, id))
        );
        Assert.Equal(submission, row.GetProperty("submission").GetInt32());
        return row;
    }

    private static bool IsOf(JsonElement row, Guid timesheet) =>
        row.GetProperty("timesheetId").GetGuid() == timesheet;
}
