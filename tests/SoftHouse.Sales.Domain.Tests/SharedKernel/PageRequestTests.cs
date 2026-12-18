using SoftHouse.SharedKernel.Paging;

namespace SoftHouse.Sales.Domain.Tests.SharedKernel;

public sealed class PageRequestTests
{
    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-5, -5, 1, 1)]
    [InlineData(3, 10_000, 3, PageRequest.MaxSize)]
    public void Out_of_range_numbers_are_brought_into_range(
        int page,
        int size,
        int expectedPage,
        int expectedSize
    )
    {
        var request = new PageRequest(page, size);

        Assert.Equal((expectedPage, expectedSize), (request.Page, request.Size));
    }

    [Fact]
    public void The_highest_page_does_not_overflow_the_offset() =>
        Assert.True(new PageRequest(int.MaxValue, PageRequest.MaxSize).Skip > 0);

    [Theory]
    [InlineData(1, new[] { 1, 2 }, true)]
    [InlineData(2, new[] { 3, 4 }, false)]
    [InlineData(3, new int[0], false)]
    public void The_extra_row_says_whether_there_is_more_and_is_not_returned(
        int page,
        int[] expected,
        bool hasMore
    )
    {
        int[] table = [1, 2, 3, 4];
        var request = new PageRequest(page, 2);

        var slice = request.ToSlice([.. table.Skip(request.Skip).Take(request.Take)]);

        Assert.Equal(expected, slice.Content);
        Assert.Equal(hasMore, slice.HasMore);
    }
}
