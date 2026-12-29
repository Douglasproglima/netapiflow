namespace NetApiFlow.Storage;

internal static class StoredInstant
{
    public static DateTime Of(DateTime value) =>
        new(value.Ticks - value.Ticks % TimeSpan.TicksPerMicrosecond, DateTimeKind.Utc);

    public static DateTime? Of(DateTime? value) => value is { } instant ? Of(instant) : null;
}
