using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.OpenOpportunity;
using SoftHouse.Sales.Application.RegisterClient;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.Seed;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using Wolverine;

namespace SoftHouse.Sales.Seed;

/// <summary>
/// Half a year of a fictional software house. Opportunities are opened in the order of the story, because the list
/// sorts by their time-ordered ids.
/// </summary>
public sealed class SalesSeeder(IMessageBus bus, IUserSnapshotRepository users)
{
    public const string AlreadySeededMessage =
        "The demo data is already here, at least in part. To play it again, start with an empty database.";

    /// <summary>The time of the run: the story is told in days before it.</summary>
    private readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

    /// <exception cref="ConflictException">The first demo client exists: nothing is added twice.</exception>
    /// <exception cref="NotFoundException">The organization is not the one the demo people work for.</exception>
    public async Task<SalesSeeded> SeedAsync(OrganizationId organizationId, CancellationToken ct)
    {
        var sam = await SellerAsync(DemoPeople.Sam);
        var sky = await SellerAsync(DemoPeople.Sky);
        var mia = await SellerAsync(DemoPeople.Mia);
        var clients = 0;
        var opportunities = 0;
        var sales = new List<DemoSale>();

        Guid bookshop;
        try
        {
            bookshop = await ClientAsync(sam, "Harbor Lane Books", "0000000001", Industry.Retail);
        }
        catch (ConflictException)
        {
            throw new ConflictException(AlreadySeededMessage);
        }
        var clinic = await ClientAsync(sky, "Blue Fern Clinic", "0000000002", Industry.Healthcare);
        var freight = await ClientAsync(sam, "Cobalt Freight", "0000000003", Industry.Logistics);
        var school = await ClientAsync(sky, "Juniper Learning", "0000000004", Industry.Education);
        var bakery = await ClientAsync(sam, "Maple Street Bakery", null, Industry.Retail);

        // Delivered: a fixed price.
        var booking = await OpenAsync(
            sky,
            200,
            clinic,
            "Appointment booking",
            ServiceKind.WebApplication,
            55_000,
            Currency.PLN
        );
        await booking.MoveAsync(195, OpportunityStage.Qualified);
        await booking.OfferAsync(
            185,
            60_000,
            Work(WorkType.Development, 300),
            Work(WorkType.ProjectManagement, 40)
        );
        await booking.MoveAsync(185, OpportunityStage.Proposal);
        sales.Add(await booking.WinAsync(170, DeliveryCourse.Finished));

        // In progress: 260 hours, 44,400 PLN.
        var shop = await OpenAsync(
            sam,
            120,
            bookshop,
            "Online shop",
            ServiceKind.WebApplication,
            40_000,
            Currency.PLN
        );
        var call = await shop.FollowUpAsync(
            119,
            FollowUpKind.PhoneCall,
            -116,
            "Ask who will run the shop on their side"
        );
        await shop.CompleteAsync(116, call);
        await shop.MoveAsync(116, OpportunityStage.Qualified);
        await shop.OfferAsync(
            110,
            null,
            Work(WorkType.Development, 200, 180),
            Work(WorkType.Testing, 60, 140)
        );
        await shop.MoveAsync(110, OpportunityStage.Proposal);
        sales.Add(await shop.WinAsync(98, DeliveryCourse.Running));

        // Stopped for a while, after two versions of the offer.
        var driverApp = await OpenAsync(
            sam,
            90,
            freight,
            "Driver app",
            ServiceKind.MobileApplication,
            20_000,
            Currency.EUR
        );
        await driverApp.MoveAsync(85, OpportunityStage.Qualified);
        await driverApp.OfferAsync(
            80,
            null,
            Work(WorkType.Design, 80, 50),
            Work(WorkType.Development, 360, 55)
        );
        await driverApp.MoveAsync(78, OpportunityStage.Negotiation);
        await driverApp.OfferAsync(
            70,
            null,
            Work(WorkType.Design, 60, 50),
            Work(WorkType.Development, 320, 55)
        );
        sales.Add(await driverApp.WinAsync(60, DeliveryCourse.OnHold));

        var refresh = await OpenAsync(
            sky,
            75,
            bakery,
            "Website refresh",
            ServiceKind.WebApplication,
            12_000,
            Currency.PLN
        );
        await refresh.OfferAsync(
            65,
            14_000,
            Work(WorkType.Design, 30),
            Work(WorkType.Development, 50)
        );
        await refresh.MoveAsync(65, OpportunityStage.Proposal);
        await refresh.LoseAsync(50, "Chose a cheaper offer");

        var courses = await OpenAsync(
            sky,
            40,
            school,
            "Course platform",
            ServiceKind.WebApplication,
            35_000,
            Currency.EUR
        );
        await courses.MoveAsync(36, OpportunityStage.Qualified);
        await courses.OfferAsync(
            30,
            38_000,
            Work(WorkType.Analysis, 60),
            Work(WorkType.Development, 520)
        );
        await courses.MoveAsync(30, OpportunityStage.Proposal);
        await courses.OfferAsync(
            14,
            34_500,
            Work(WorkType.Analysis, 40),
            Work(WorkType.Development, 480)
        );
        await courses.MoveAsync(12, OpportunityStage.Negotiation);
        await courses.FollowUpAsync(
            5,
            FollowUpKind.Meeting,
            2,
            "Go through the second offer together"
        );

        // Sold the day before yesterday, waiting for a project manager.
        var support = await OpenAsync(
            sam,
            30,
            bookshop,
            "Support contract",
            ServiceKind.Maintenance,
            12_000,
            Currency.PLN
        );
        await support.OfferAsync(9, null, Work(WorkType.Support, 80, 160));
        await support.MoveAsync(9, OpportunityStage.Proposal);
        sales.Add(await support.WinAsync(2, DeliveryCourse.Waiting));

        var dashboard = await OpenAsync(
            sky,
            25,
            freight,
            "Warehouse dashboard",
            ServiceKind.WebApplication,
            18_000,
            Currency.EUR
        );
        await dashboard.MoveAsync(20, OpportunityStage.Qualified);
        await dashboard.OfferAsync(
            15,
            null,
            Work(WorkType.Development, 240, 60),
            Work(WorkType.DevOps, 30, 65)
        );
        await dashboard.MoveAsync(15, OpportunityStage.Proposal);
        // Overdue on purpose.
        await dashboard.FollowUpAsync(
            8,
            FollowUpKind.PhoneCall,
            -1,
            "Ask what they think of the offer"
        );

        var review = await OpenAsync(
            mia,
            12,
            clinic,
            "Security review",
            ServiceKind.Consulting,
            9_000,
            Currency.PLN
        );
        await review.MoveAsync(7, OpportunityStage.Qualified);
        await review.FollowUpAsync(7, FollowUpKind.Email, 4, "Send the scope of the review");

        await OpenAsync(
            sam,
            3,
            bakery,
            "Loyalty app",
            ServiceKind.MobileApplication,
            25_000,
            Currency.PLN
        );

        // From here Operations tells the story.
        await bus.PublishAsync(new DemoSalesWon(organizationId.Value, sales, _now));
        return new SalesSeeded(clients, opportunities);

        async Task<SalesActor> SellerAsync(Guid id)
        {
            var user = await OrganizationAccess.UserAsync(users, id, organizationId, ct);
            return SalesActor.From(user.ToRef(), user.Roles);
        }

        async Task<Guid> ClientAsync(
            SalesActor seller,
            string name,
            string? taxId,
            Industry industry
        )
        {
            using (SeedClock.At(_now.AddDays(-210)))
            {
                var registered = await bus.InvokeAsync<ClientRegistered>(
                    new RegisterClient(organizationId.Value, name, taxId, industry, seller.User),
                    ct
                );
                clients++;
                return registered.ClientId;
            }
        }

        async Task<DemoDeal> OpenAsync(
            SalesActor seller,
            int daysAgo,
            Guid clientId,
            string title,
            ServiceKind serviceKind,
            decimal estimatedValue,
            Currency currency
        )
        {
            using (SeedClock.At(_now.AddDays(-daysAgo)))
            {
                var opened = await bus.InvokeAsync<OpportunityOpened>(
                    new OpenOpportunity(
                        organizationId.Value,
                        title,
                        clientId,
                        serviceKind,
                        estimatedValue,
                        currency,
                        null,
                        seller
                    ),
                    ct
                );
                opportunities++;
                return new DemoDeal(bus, opened, seller, _now, ct);
            }
        }
    }

    private static OfferLineInput Work(WorkType type, decimal hours, decimal? hourlyRate = null) =>
        new(type, hours, hourlyRate);
}

/// <summary>What Sales added. The projects follow a moment later in Operations.</summary>
public sealed record SalesSeeded(int Clients, int Opportunities);
