using System.Data.Common;
using NetApiFlow.Instrumentation;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Instrumentation;

public class DriverCancellationTests
{
    private sealed class FakeDriverException : DbException
    {
    }

    private static FakeDriverException WithErrorNumber(object? errorNumber)
    {
        var exception = new FakeDriverException();
        if (errorNumber is not null)
        {
            exception.Data[SqlClientDiagnosticNames.ErrorNumberDataKey] = errorNumber;
        }

        return exception;
    }

    [Fact]
    public void IsReportedBy_WhenTheDriverSetsTheClientSideErrorNumber_ReturnsTrue() =>
        DriverCancellation.IsReportedBy(WithErrorNumber("0")).ShouldBeTrue();

    [Theory]
    [InlineData("8134")]
    [InlineData("208")]
    [InlineData("-2")]
    [InlineData("00")]
    [InlineData("")]
    public void IsReportedBy_WhenTheErrorNumberIsAnother_ReturnsFalse(string errorNumber) =>
        DriverCancellation.IsReportedBy(WithErrorNumber(errorNumber)).ShouldBeFalse();

    [Fact]
    public void IsReportedBy_WhenTheDriverSetsNoErrorNumber_ReturnsFalse() =>
        DriverCancellation.IsReportedBy(WithErrorNumber(null)).ShouldBeFalse();

    [Fact]
    public void IsReportedBy_WhenTheErrorNumberIsNotText_ReturnsFalse() =>
        DriverCancellation.IsReportedBy(WithErrorNumber(0)).ShouldBeFalse();

    [Fact]
    public void IsReportedBy_WhenTheExceptionIsNotADatabaseException_ReturnsFalse()
    {
        var exception = new InvalidOperationException();
        exception.Data[SqlClientDiagnosticNames.ErrorNumberDataKey] = "0";

        DriverCancellation.IsReportedBy(exception).ShouldBeFalse();
    }
}
