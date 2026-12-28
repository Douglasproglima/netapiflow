using System.Data.Common;

namespace NetApiFlow.Instrumentation;

internal static class DriverCancellation
{
    private const string EntityFrameworkSaveFailure = "Microsoft.EntityFrameworkCore.DbUpdateException";

    public static bool IsReportedBy(Exception exception) =>
        IsRaisedByTheDriver(exception)
        || (exception.GetType().FullName == EntityFrameworkSaveFailure
            && exception.InnerException is { } cause
            && IsRaisedByTheDriver(cause));

    private static bool IsRaisedByTheDriver(Exception exception) =>
        exception is DbException
        && exception.Data[SqlClientDiagnosticNames.ErrorNumberDataKey] is string errorNumber
        && string.Equals(errorNumber, SqlClientDiagnosticNames.ClientSideErrorNumber, StringComparison.Ordinal);
}
