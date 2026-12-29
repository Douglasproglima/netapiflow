using System.Diagnostics;

namespace SamplingApp;

internal sealed class ExportedSpans
{
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(10);

    public List<Activity> ByTheApp { get; } = [];

    public List<Activity> ByASeparateProvider { get; } = [];

    public IEnumerable<Activity> All => ByTheApp.Concat(ByASeparateProvider);

    public async Task WaitUntilSettledAsync()
    {
        var waited = Stopwatch.StartNew();
        var count = -1;
        while (waited.Elapsed < LongestWait)
        {
            var now = ByTheApp.Count + ByASeparateProvider.Count;
            if (now == count)
            {
                return;
            }

            count = now;
            await Task.Delay(QuietPeriod);
        }
    }
}
