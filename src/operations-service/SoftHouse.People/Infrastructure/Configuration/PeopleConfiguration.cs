using Marten;
using Marten.Schema;
using SoftHouse.People.Documents;

namespace SoftHouse.People.Infrastructure.Configuration;

/// <summary>What people put in the store.</summary>
internal static class PeopleConfiguration
{
    public static void Configure(StoreOptions options)
    {
        options.Schema.For<Organization>().DatabaseSchemaName(PeopleModule.Schema);
        options
            .Schema.For<Person>()
            .DatabaseSchemaName(PeopleModule.Schema)
            // A change made while the provider was being told about the one before it must not be taken for told.
            .UseOptimisticConcurrency(true)
            .Index(person => person.OrganizationId)
            // Over all organizations: people sign in with it, and the provider has one list of accounts.
            .Index(
                person => person.Email,
                index =>
                {
                    index.IsUnique = true;
                    index.Casing = ComputedIndex.Casings.Lower;
                }
            );
    }
}
