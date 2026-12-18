using System.Diagnostics;

namespace SoftHouse.IntegrationTests.Shared;

/// <summary>
/// For what becomes true a moment later - an async projection, a message handled by the other host: the assertion is
/// repeated until it passes, so a test waits exactly as long as it must and never sleeps for a guessed time.
/// </summary>
public static class Eventually
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);

    /// <exception cref="TimeoutException">
    /// It never passed; the message and the inner exception say how it failed the last time.
    /// </exception>
    public static async Task AssertAsync(Func<Task> assertion, TimeSpan? timeout = null)
    {
        var limit = timeout ?? DefaultTimeout;
        var elapsed = Stopwatch.StartNew();

        while (true)
        {
            try
            {
                await assertion();
                return;
            }
            catch (Exception exception)
            {
                if (elapsed.Elapsed >= limit)
                    throw new TimeoutException(
                        $"Still failing after {limit}: {exception.Message}",
                        exception
                    );
            }

            await Task.Delay(Interval);
        }
    }
}
