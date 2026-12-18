using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace SoftHouse.Reports.ReadModel;

/// <summary>
/// The tables of one report. Marten writes them (the projection is in Delivery) and creates them with the rest of its
/// store, so there are no EF Core migrations. Another report gets a context of its own: every projection brings all
/// the tables of its context into the store.
/// </summary>
public sealed class ProjectBudgetDbContext(DbContextOptions<ProjectBudgetDbContext> options)
    : DbContext(options)
{
    private const string Schema = "reports";

    public DbSet<ProjectBudgetRow> Projects => Set<ProjectBudgetRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProjectBudgetRow>(project =>
        {
            project.ToTable("project_budget", Schema);
            project.Property(p => p.Id).ValueGeneratedNever();
            project.HasIndex(p => p.OrganizationId);
            // Owned: whoever loads a project, the projection included, has its lines.
            project.OwnsMany(
                p => p.Lines,
                line =>
                {
                    line.ToTable("project_budget_line", Schema);
                    line.WithOwner().HasForeignKey("ProjectId");
                    line.HasKey("ProjectId", nameof(ProjectBudgetLineRow.WorkType));
                }
            );
        });

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        foreach (var property in entity.GetProperties())
            property.SetColumnName(JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
    }
}
