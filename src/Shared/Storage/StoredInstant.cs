namespace NetApiFlow.Storage;

internal static class StoredInstant
{
    public static DateTime Of(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;
        return new DateTime(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMicrosecond, DateTimeKind.Utc);
    }

    public static DateTime? Of(DateTime? value) => value is { } instant ? Of(instant) : null;
}
