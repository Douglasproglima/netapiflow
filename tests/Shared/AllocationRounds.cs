namespace NetApiFlow.TestSupport;

internal sealed class AllocationRounds
{
    private const int WarmUpRounds = 3;
    private const int MeasuredRounds = 10;

    private readonly long[] _bytesOfEachRound;

    private AllocationRounds(long[] bytesOfEachRound) => _bytesOfEachRound = bytesOfEachRound;

    public long Smallest => _bytesOfEachRound.Min();

    public static AllocationRounds Measure(Action round)
    {
        for (var warmUp = 0; warmUp < WarmUpRounds; warmUp++)
        {
            round();
        }

        var bytesOfEachRound = new long[MeasuredRounds];
        for (var index = 0; index < bytesOfEachRound.Length; index++)
        {
            bytesOfEachRound[index] = BytesAllocatedOnThisThreadBy(round);
        }

        return new AllocationRounds(bytesOfEachRound);
    }

    public static async Task<AllocationRounds> MeasureAsync(Func<Task<long>> roundThatMeasuresItsOwnThread)
    {
        for (var warmUp = 0; warmUp < WarmUpRounds; warmUp++)
        {
            await roundThatMeasuresItsOwnThread();
        }

        var bytesOfEachRound = new long[MeasuredRounds];
        for (var index = 0; index < bytesOfEachRound.Length; index++)
        {
            bytesOfEachRound[index] = await roundThatMeasuresItsOwnThread();
        }

        return new AllocationRounds(bytesOfEachRound);
    }

    public static long BytesAllocatedOnThisThreadBy(Action round)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        round();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    public override string ToString() =>
        $"bytes allocated in each of the {_bytesOfEachRound.Length} measured rounds: {string.Join(", ", _bytesOfEachRound)}";
}
