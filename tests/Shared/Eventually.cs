using System.Diagnostics;

namespace NetApiFlow.TestSupport;

internal static class Eventually
{
    private static readonly TimeSpan PollingInterval = TimeSpan.FromMilliseconds(20);

    public static Task<bool> TrueAsync(Func<bool> condition, TimeSpan patience) =>
        TrueAsync(() => Task.FromResult(condition()), patience);

    public static async Task<bool> TrueAsync(Func<Task<bool>> condition, TimeSpan patience)
    {
        var started = Stopwatch.GetTimestamp();
        while (!await condition())
        {
            if (Stopwatch.GetElapsedTime(started) >= patience)
            {
                return false;
            }

            await Task.Delay(PollingInterval);
        }

        return true;
    }

    public static Task<T?> ValueAsync<T>(Func<T?> read, TimeSpan patience)
        where T : class =>
        ValueAsync<T>(() => Task.FromResult(read()), patience);

    public static async Task<T?> ValueAsync<T>(Func<Task<T?>> read, TimeSpan patience)
        where T : class
    {
        T? value = null;
        await TrueAsync(async () => (value = await read()) is not null, patience);
        return value;
    }
}
