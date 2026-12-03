using System.Data.Common;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetApiFlow.Domain;
using NetApiFlow.Instrumentation;
using NetApiFlow.Recording;
using NetApiFlow.TestSupport;
using NSubstitute;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Instrumentation;

public class SqlClientCommandListenerTwoHostsTests
{
    private sealed class Host : IDisposable
    {
        private readonly FlowActivityListener _activityListener;

        public Host(ExternalActivitySource externalSources)
        {
            var options = Options.Create(new NetApiFlowOptions { ExternalSources = externalSources });
            Recorder = new FlowRecorder(options);
            _activityListener = new FlowActivityListener(Recorder, options, NullLoggerFactory.Instance);
            SqlClient = new SqlClientCommandListener(Recorder, options, NullLogger<SqlClientCommandListener>.Instance);
        }

        public FlowRecorder Recorder { get; }

        public SqlClientCommandListener SqlClient { get; }

        public void Dispose()
        {
            SqlClient.Dispose();
            _activityListener.Dispose();
        }
    }

    private static KeyValuePair<string, object?> CommandBeforeEvent()
    {
        var command = Substitute.For<DbCommand>();
        command.CommandText.Returns("SELECT Id FROM Orders");
        IReadOnlyList<KeyValuePair<string, object>> payload =
        [
            new(SqlClientDiagnosticNames.OperationIdKey, Guid.NewGuid()),
            new(SqlClientDiagnosticNames.CommandKey, command),
        ];
        return new KeyValuePair<string, object?>(SqlClientDiagnosticNames.CommandBefore, payload);
    }

    private static List<FlowSpan> DatabaseSpansOf(Host host, string traceId) =>
        host.Recorder.GetActiveTrace(traceId)!.Spans.Where(span => span.Component == SqlClientDiagnosticNames.Component).ToList();

    [Fact]
    public void OnNext_WithTwoHostsThatRecordTheDriver_RecordsTheCommandOfARequestOnce()
    {
        using var first = new Host(ExternalActivitySource.SqlClient);
        using var second = new Host(ExternalActivitySource.SqlClient);
        using var serverActivity = new Activity("RequestOfTheSecondHost");
        serverActivity.Start();
        var traceId = FlowTestRequest.Begin(second.Recorder, serverActivity);
        var processWideEvent = CommandBeforeEvent();

        first.SqlClient.OnNext(processWideEvent);
        second.SqlClient.OnNext(processWideEvent);

        DatabaseSpansOf(second, traceId).Count.ShouldBe(1);
    }

    [Fact]
    public void OnNext_InARequestOfAHostThatDoesNotRecordTheDriver_RecordsNothingEvenWhenAnotherHostDoes()
    {
        using var recording = new Host(ExternalActivitySource.SqlClient);
        using var notRecording = new Host(ExternalActivitySource.None);
        using var serverActivity = new Activity("RequestOfTheHostThatDoesNotRecord");
        serverActivity.Start();
        var traceId = FlowTestRequest.Begin(notRecording.Recorder, serverActivity);
        var processWideEvent = CommandBeforeEvent();

        recording.SqlClient.OnNext(processWideEvent);
        notRecording.SqlClient.OnNext(processWideEvent);

        DatabaseSpansOf(notRecording, traceId).ShouldBeEmpty();
    }
}
