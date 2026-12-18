using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace SoftHouse.Sales.Reports.ReadModel;

/// <summary>
/// The table of one report. Marten writes it (the projection is in Sales) and creates it with the rest of its store, so
/// there are no EF Core migrations. Another report gets a context of its own: every projection brings all the tables of
/// its context into the store.
/// </summary>
public sealed class SalesFunnelDbContext(DbContextOptions<SalesFunnelDbContext> options)
    : DbContext(options)
{
    public DbSet<SalesFunnelRow> Opportunities => Set<SalesFunnelRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SalesFunnelRow>(opportunity =>
        {
            opportunity.ToTable("sales_funnel", "reports");
            opportunity.Property(o => o.Id).ValueGeneratedNever();
            opportunity.HasIndex(o => new { o.OrganizationId, o.OpenedAt });
        });

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        foreach (var property in entity.GetProperties())
            property.SetColumnName(JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
    }
}
