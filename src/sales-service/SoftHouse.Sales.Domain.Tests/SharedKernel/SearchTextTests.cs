using SoftHouse.SharedKernel.Paging;

namespace SoftHouse.Sales.Domain.Tests.SharedKernel;

public sealed class SearchTextTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    [InlineData("\0")]
    public void Nothing_typed_means_any(string? value) => Assert.Null(SearchText.Normalize(value));

    [Theory]
    [InlineData("  Acme   Robotics ", "Acme Robotics")]
    [InlineData("Acme\0Robotics", "Acme Robotics")]
    [InlineData("100%_\\", "100%_\\")]
    public void Only_stray_spaces_and_control_characters_go(string value, string expected) =>
        Assert.Equal(expected, SearchText.Normalize(value));

    [Fact]
    public void Too_long_a_text_is_cut() =>
        Assert.Equal(SearchText.MaxLength, SearchText.Normalize(new string('a', 5_000))?.Length);
}
