using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace SoftHouse.Reports.ReadModel;

/// <summary>
/// The tables of the report of people's hours, written by a projection in Timesheets. Why it is a context of its own:
/// <see cref="ProjectBudgetDbContext"/>.
/// </summary>
public sealed class PersonMonthDbContext(DbContextOptions<PersonMonthDbContext> options)
    : DbContext(options)
{
    private const string Schema = "reports";
    private const string TimesheetId = "TimesheetId";

    public DbSet<PersonMonthRow> Months => Set<PersonMonthRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PersonMonthRow>(month =>
        {
            month.ToTable("person_month", Schema);
            month.Property(m => m.Id).ValueGeneratedNever();
            month.HasIndex(m => new { m.OrganizationId, m.Month });
            month.OwnsMany(
                m => m.Projects,
                project =>
                {
                    project.ToTable("person_month_project", Schema);
                    project.WithOwner().HasForeignKey(TimesheetId);
                    project.HasKey(TimesheetId, nameof(PersonMonthProjectRow.ProjectId));
                }
            );
            month.OwnsMany(
                m => m.Entries,
                entry =>
                {
                    entry.ToTable("person_month_entry", Schema);
                    entry.WithOwner().HasForeignKey(TimesheetId);
                    entry.HasKey(TimesheetId, nameof(PersonMonthEntryRow.EntryId));
                }
            );
        });

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        foreach (var property in entity.GetProperties())
            property.SetColumnName(JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
    }
}
