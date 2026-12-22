using System.Data.Common;

namespace NetApiFlow.Instrumentation;

internal static class DriverCancellation
{
    public static bool IsReportedBy(Exception exception) =>
        exception is DbException
        && exception.Data[SqlClientDiagnosticNames.ErrorNumberDataKey] is string errorNumber
        && string.Equals(errorNumber, SqlClientDiagnosticNames.ClientSideErrorNumber, StringComparison.Ordinal);
}
