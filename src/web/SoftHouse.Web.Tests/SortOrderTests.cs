using SoftHouse.ApiClient.Sales.Models;
using SoftHouse.Web.Common;

namespace SoftHouse.Web.Tests;

public sealed class SortOrderTests
{
    [Theory]
    [InlineData(null, ClientSort.Name, false)]
    [InlineData("Since", ClientSort.Since, false)]
    [InlineData("Since-desc", ClientSort.Since, true)]
    [InlineData("Name-desc", ClientSort.Name, true)]
    [InlineData("Nothing-desc", ClientSort.Name, false)]
    [InlineData("99", ClientSort.Name, false)]
    public void The_address_says_the_order(string? text, ClientSort by, bool descending) =>
        Assert.Equal(new SortOrder<ClientSort>(by, descending), SortOrder<ClientSort>.Parse(text));

    [Fact]
    public void Another_click_on_a_heading_turns_the_order_round()
    {
        var usual = SortOrder<ClientSort>.Parse(null);
        var since = usual.Choose(ClientSort.Since);

        Assert.Equal("Since", since.ToAddress());
        Assert.Equal("Since-desc", since.Choose(ClientSort.Since).ToAddress());
        Assert.Equal("Since", since.Choose(ClientSort.Since).Choose(ClientSort.Since).ToAddress());
        Assert.Equal("Name-desc", usual.Choose(ClientSort.Name).ToAddress());
        Assert.Null(since.Choose(ClientSort.Name).ToAddress());
    }
}
