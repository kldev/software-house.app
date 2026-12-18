using SoftHouse.IntegrationTests.Shared;

namespace SoftHouse.IntegrationTests.Sales.Shared;

public sealed class EventuallyTests
{
    [Fact]
    public async Task Repeats_the_assertion_until_it_passes()
    {
        var attempts = 0;

        await Eventually.AssertAsync(() =>
        {
            attempts++;
            Assert.Equal(3, attempts);
            return Task.CompletedTask;
        });

        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task Says_how_the_assertion_failed_the_last_time()
    {
        var attempts = 0;

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() =>
            Eventually.AssertAsync(
                () => throw new InvalidOperationException($"attempt {++attempts}"),
                TimeSpan.FromMilliseconds(120)
            )
        );

        Assert.True(attempts > 1);
        Assert.EndsWith($"attempt {attempts}", thrown.Message);
        Assert.IsType<InvalidOperationException>(thrown.InnerException);
    }
}
