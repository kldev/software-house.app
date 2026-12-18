using SoftHouse.Sales.Application.Port;
using SoftHouse.SharedKernel;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

public sealed class SalesFunnelTests
{
    [Fact]
    public void Counts_who_got_to_a_stage_who_is_there_and_who_was_lost_after_it()
    {
        var funnel = SalesFunnel.From([
            new(OpportunityStage.Lead, OpportunityStage.Lead, Currency.PLN, 4, 40_000),
            // Back from a negotiation to a new proposal.
            new(OpportunityStage.Proposal, OpportunityStage.Negotiation, Currency.PLN, 1, 10_000),
            new(OpportunityStage.Proposal, OpportunityStage.Proposal, Currency.PLN, 1, 5_000),
            new(OpportunityStage.Proposal, OpportunityStage.Proposal, Currency.EUR, 1, 3_000),
            new(OpportunityStage.Lost, OpportunityStage.Qualified, Currency.PLN, 1, 9_000),
            new(OpportunityStage.Won, OpportunityStage.Won, Currency.PLN, 2, 70_000),
        ]);

        Assert.Equal((10, 2, 1, 66.7m), (funnel.Opened, funnel.Won, funnel.Lost, funnel.WinRate));
        Assert.Equal(
            [
                (OpportunityStage.Lead, 10, 100m, 4, 0),
                (OpportunityStage.Qualified, 6, 60m, 0, 1),
                (OpportunityStage.Proposal, 5, 50m, 3, 0),
                (OpportunityStage.Negotiation, 3, 30m, 0, 0),
                (OpportunityStage.Won, 2, 20m, 2, 0),
            ],
            funnel.Stages.Select(s =>
                (s.Stage, s.Reached, s.ReachedPercent, s.Current, s.LostAfter)
            )
        );
        Assert.Equal(
            [new(15_000, Currency.PLN), new(3_000, Currency.EUR)],
            funnel.Stages[2].Values.OrderByDescending(value => value.Value)
        );
    }

    [Fact]
    public void Without_opportunities_every_stage_is_empty_and_there_is_no_win_rate()
    {
        var funnel = SalesFunnel.From([]);

        Assert.Null(funnel.WinRate);
        Assert.Equal(5, funnel.Stages.Count);
        Assert.All(funnel.Stages, stage =>
            Assert.Equal((0, 0m), (stage.Reached, stage.ReachedPercent))
        );
    }
}
