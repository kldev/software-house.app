using Marten;
using Marten.Schema;
using Weasel.Postgresql;
using Weasel.Postgresql.Tables;

namespace SoftHouse.Sales.Infrastructure.Configuration;

/// <summary>
/// An index that finds a piece of a text, in any letter case (ILIKE '%text%'). It needs at least three letters;
/// for fewer PostgreSQL reads the organization's rows.
/// </summary>
internal static class TrigramIndex
{
    private const string ExtensionName = "pg_trgm";

    /// <summary>The owner of a database may add this extension to it; no superuser is needed.</summary>
    public static void AddExtension(StoreOptions options) =>
        options.Storage.ExtendedSchemaObjects.Add(new Extension(ExtensionName));

    public static void Configure(ComputedIndex index, string name)
    {
        index.Name = name;
        index.Method = IndexMethod.gin;
        index.Mask = "? gin_trgm_ops";
    }
}
