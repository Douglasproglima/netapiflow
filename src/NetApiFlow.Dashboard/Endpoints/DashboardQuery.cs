using System.Globalization;
using Microsoft.AspNetCore.Http;
using NetApiFlow.Domain;

namespace NetApiFlow.Dashboard.Endpoints;

internal sealed record TraceFilters(FlowStatus? Status, DateTime? From, DateTime? To, long? MinDurationMicros, int Page, int PageSize);

internal static class DashboardQuery
{
    private const string WholeNumber = "a whole number";
    private const string IsoDate = "an ISO 8601 date and time, for example " + DashboardProblems.DateExample;
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 200;

    private static readonly string[] AllStatusNames = Enum.GetNames<FlowStatus>();
    private static readonly string StatusNames = string.Join(", ", AllStatusNames);

    public static bool TryReadTraceFilters(
        string? status, string? from, string? to, string? minDurationMicros, string? page, string? pageSize,
        out TraceFilters filters, out IResult refusal)
    {
        filters = default!;
        if (!TryReadStatus(status, out var parsedStatus, out refusal)
            || !TryReadWindow(from, to, out var parsedFrom, out var parsedTo, out refusal)
            || !TryReadNumber(minDurationMicros, "minDurationMicros", out long? parsedMinDuration, out refusal)
            || !TryReadNumber(page, "page", out int? parsedPage, out refusal)
            || !TryReadNumber(pageSize, "pageSize", out int? parsedPageSize, out refusal))
        {
            return false;
        }

        var resolvedPage = parsedPage ?? 1;
        var resolvedPageSize = parsedPageSize ?? DefaultPageSize;
        if (resolvedPage < 1)
        {
            refusal = DashboardProblems.PageTooSmall(resolvedPage);
            return false;
        }

        if (resolvedPageSize < 1 || resolvedPageSize > MaxPageSize)
        {
            refusal = DashboardProblems.PageSizeOutOfRange(resolvedPageSize);
            return false;
        }

        filters = new TraceFilters(parsedStatus, parsedFrom, parsedTo, parsedMinDuration, resolvedPage, resolvedPageSize);
        refusal = null!;
        return true;
    }

    public static bool TryReadWindow(string? from, string? to, out DateTime? parsedFrom, out DateTime? parsedTo, out IResult refusal)
    {
        parsedTo = null;
        if (!TryReadDate(from, "from", out parsedFrom, out refusal) || !TryReadDate(to, "to", out parsedTo, out refusal))
        {
            return false;
        }

        refusal = null!;
        return true;
    }

    private static bool TryReadStatus(string? raw, out FlowStatus? value, out IResult refusal)
    {
        value = null;
        refusal = null!;
        if (raw is null)
        {
            return true;
        }

        var name = AllStatusNames.FirstOrDefault(candidate => candidate.Equals(raw, StringComparison.OrdinalIgnoreCase));
        if (name is not null)
        {
            value = Enum.Parse<FlowStatus>(name);
            return true;
        }

        refusal = DashboardProblems.NotValid("status", raw, $"one of: {StatusNames}");
        return false;
    }

    private static bool TryReadDate(string? raw, string name, out DateTime? value, out IResult refusal)
    {
        value = null;
        refusal = null!;
        if (raw is null)
        {
            return true;
        }

        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal | DateTimeStyles.AllowWhiteSpaces, out var parsed))
        {
            value = parsed;
            return true;
        }

        refusal = DashboardProblems.NotValid(name, raw, IsoDate);
        return false;
    }

    private static bool TryReadNumber<T>(string? raw, string name, out T? value, out IResult refusal)
        where T : struct, IParsable<T>
    {
        value = null;
        refusal = null!;
        if (raw is null)
        {
            return true;
        }

        if (T.TryParse(raw, CultureInfo.InvariantCulture, out var parsed))
        {
            value = parsed;
            return true;
        }

        refusal = DashboardProblems.NotValid(name, raw, WholeNumber);
        return false;
    }
}
