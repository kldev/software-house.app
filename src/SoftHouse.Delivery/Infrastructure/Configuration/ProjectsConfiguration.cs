using Marten;
using SoftHouse.Delivery.Events;

namespace SoftHouse.Delivery.Infrastructure.Configuration;

/// <summary>What projects put in the store.</summary>
internal static class ProjectsConfiguration
{
    public static void Configure(StoreOptions options) =>
        options.Events.AddEventType<ProjectPlanned>();
}
