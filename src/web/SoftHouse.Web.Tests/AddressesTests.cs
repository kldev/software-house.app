using Microsoft.AspNetCore.Components;
using SoftHouse.Web.Common;

namespace SoftHouse.Web.Tests;

public sealed class AddressesTests
{
    [Theory]
    [InlineData("opportunities", "Won", "opportunities?stage=Won")]
    [InlineData("opportunities?stage=Lead", "Won", "opportunities?stage=Won")]
    [InlineData("opportunities?search=oak", "Won", "opportunities?search=oak&stage=Won")]
    [InlineData("opportunities?search=oak&stage=Lead", null, "opportunities?search=oak")]
    [InlineData("opportunities?stage=Lead", null, "opportunities")]
    [InlineData("opportunities?stage=Lead", "  ", "opportunities")]
    public void One_filter_changes_and_the_others_stay(string at, string? value, string expected) =>
        Assert.Equal(expected, new At(at).With("stage", value));

    [Fact]
    public void Typed_text_is_escaped() =>
        Assert.Equal(
            "clients?industry=Retail&search=100%25%20%26%20more",
            new At("clients?industry=Retail").With("search", "100% & more")
        );

    private sealed class At : NavigationManager
    {
        public At(string address) => Initialize("http://localhost/", $"http://localhost/{address}");
    }
}
