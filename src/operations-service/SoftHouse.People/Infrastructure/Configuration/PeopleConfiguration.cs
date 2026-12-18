using Marten;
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
            .Index(person => person.OrganizationId);
    }
}
