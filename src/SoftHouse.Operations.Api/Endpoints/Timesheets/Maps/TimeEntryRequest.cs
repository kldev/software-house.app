using System.ComponentModel;
using SoftHouse.SharedKernel;
using SoftHouse.Timesheets.Application;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

/// <summary>The body of both a new entry and a changed one.</summary>
// ReSharper disable once ClassNeverInstantiated.Global - created by the JSON deserializer
internal sealed record TimeEntryRequest(
    [property: Description("A project you are on the team of on that day.")] Guid? ProjectId,
    [property: Description("The day of the work, not in the future.")] DateOnly? Day,
    [property: Description("One of the kinds of work you do on that project.")] WorkType? WorkType,
    [property: Description("In quarters of an hour: 0.25, 7.5. At most 24 in a day.")]
        decimal? Hours,
    [property: Description("What was done, up to 500 characters.")] string? Description
)
{
    public TimeEntryInput ToInput() => new(ProjectId, Day, WorkType, Hours, Description);
}
