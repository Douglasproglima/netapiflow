using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetApiFlow.Instrumentation;
using NetApiFlow.Recording;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Instrumentation;

public class FlowActivityListenerTests
{
    private static (FlowRecorder recorder, FlowActivityListener subject, string traceId, Activity root) Arrange(
        NetApiFlowOptions? options = null)
    {
        var wrappedOptions = Options.Create(options ?? new NetApiFlowOptions());
        var recorder = new FlowRecorder(wrappedOptions);
        var subject = new FlowActivityListener(recorder, wrappedOptions, NullLoggerFactory.Instance);

        var root = new Activity("TestRoot");
        root.Start();
        var traceId = FlowTestRequest.Begin(recorder, root, "GET", "/api/test");

        return (recorder, subject, traceId, root);
    }

    [Fact]
    public void Sample_WhenTracingIsEnabledAndTraceIsTracked_RecordsSpanWithComponentOperationAndType()
    {
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;

        using (Flow.Step("StockService", "ReserveAsync", ComponentType.Service))
        {
        }

        var trace = recorder.GetActiveTrace(traceId);
        trace.ShouldNotBeNull();
        trace.Spans.Count.ShouldBe(1);
        var span = trace.Spans[0];
        span.Component.ShouldBe("StockService");
        span.Operation.ShouldBe("ReserveAsync");
        span.Type.ShouldBe(ComponentType.Service);
        span.Status.ShouldBe(FlowStatus.Success);
        span.DurationMicros.ShouldNotBeNull();
    }

    [Fact]
    public void ActivityStarted_WithExternalSourcesHttpClient_ObservesSystemNetHttpActivityAsASpan()
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.HttpClient });
        using var _ = subject;
        using var __ = root;
        using var httpClientSource = new ActivitySource(HttpClientActivityTagNames.SourceName);

        using (httpClientSource.StartActivity("System.Net.Http.HttpRequestOut"))
        {
        }

        recorder.GetActiveTrace(traceId)!.Spans.Count.ShouldBe(1);
    }

    [Fact]
    public void ActivityStarted_WithDefaultExternalSources_DoesNotObserveSystemNetHttpActivity()
    {
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;
        using var httpClientSource = new ActivitySource(HttpClientActivityTagNames.SourceName);

        using (httpClientSource.StartActivity("System.Net.Http.HttpRequestOut"))
        {
        }

        recorder.GetActiveTrace(traceId)!.Spans.ShouldBeEmpty();
    }

    [Fact]
    public void Sample_WhenDisabled_ReturnsNoneAndDoesNotRecordASpan()
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { Enabled = false });
        using var _ = subject;
        using var __ = root;

        // Warm up: let the JIT compile Step() once before measuring.
        using (Flow.Step("Component", "Operation"))
        {
        }

        var before = GC.GetAllocatedBytesForCurrentThread();

        using (Flow.Step("Component", "Operation"))
        {
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        // No Activity, FlowSpan or recorder update happens on this path; the small residual
        // allocation is only the tags collection built before Sample rejects the span.
        (after - before).ShouldBeLessThan(320);
        recorder.GetActiveTrace(traceId)!.Spans.ShouldBeEmpty();
    }

    [Fact]
    public void OnActivityStarted_RootSpan_RecordsNullParentEvenWithAnAmbientNonFlowParentActivity()
    {
        // `root` mimics ASP.NET Core's own request Activity: a real ambient parent, but never
        // recorded as a NetApiFlow span (different ActivitySource, not listened to). The contract
        // requires the trace's root span to report `parentSpanId: null`
        // regardless, so the frontend's root-detection (`parentSpanId === null`) always finds one.
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;

        using (Flow.Step("OrdersController", "Get", ComponentType.Controller))
        {
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single();
        span.ParentSpanId.ShouldBeNull();
    }

    [Fact]
    public void OnActivityStarted_NestedSpan_RecordsTheRealNetApiFlowParent()
    {
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;

        using (Flow.Step("Outer", "Op", ComponentType.Service))
        {
            using (Flow.Step("Inner", "Op", ComponentType.Repository))
            {
            }
        }

        var spans = recorder.GetActiveTrace(traceId)!.Spans;
        var outer = spans.Single(s => s.Component == "Outer");
        var inner = spans.Single(s => s.Component == "Inner");

        outer.ParentSpanId.ShouldBeNull();
        inner.ParentSpanId.ShouldBe(outer.SpanId);
    }

    [Fact]
    public void ActivityStopped_WhenDescendantSpanErrors_MarksAncestorsErrorWithoutIsErrorOrigin()
    {
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;

        using (Flow.Step("Outer", "Op", ComponentType.Service))
        {
            var inner = Flow.Step("Inner", "Op", ComponentType.Repository);
            inner.MarkError(new InvalidOperationException("boom"));
            inner.Dispose();
        }

        var spans = recorder.GetActiveTrace(traceId)!.Spans;
        var outerSpan = spans.Single(s => s.Component == "Outer");
        var innerSpan = spans.Single(s => s.Component == "Inner");

        innerSpan.Status.ShouldBe(FlowStatus.Error);
        innerSpan.IsErrorOrigin.ShouldBeTrue();
        outerSpan.Status.ShouldBe(FlowStatus.Error);
        outerSpan.IsErrorOrigin.ShouldBeFalse();
    }

    [Fact]
    public void ActivityStopped_WithCustomTag_CopiesItToSpanTagsAndExcludesReservedNetApiFlowTags()
    {
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;

        using (var step = Flow.Step("OrdersService", "Reserve", ComponentType.Service))
        {
            step.Tag("order_id", "123");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single();
        span.Tags["order_id"].ShouldBe("123");
        span.Tags.Keys.ShouldNotContain(key => key.StartsWith("netapiflow.", StringComparison.Ordinal));
    }

    [Fact]
    public void ActivityStopped_WithTagValueLongerThanMaxTagValueLength_TruncatesTheValue()
    {
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;
        var longValue = new string('a', 5000);

        using (var step = Flow.Step("Component", "Operation"))
        {
            step.Tag("payload", longValue);
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single();
        span.Tags["payload"].ShouldBe(longValue[..4000]);
    }

    [Fact]
    public void ActivityStopped_WithMoreTagsThanMaxTagsPerSpan_KeepsOnlyTheFirstTagsInArrivalOrder()
    {
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;

        using (var step = Flow.Step("Component", "Operation"))
        {
            for (var i = 0; i < 25; i++)
            {
                step.Tag($"tag-{i}", i.ToString(CultureInfo.InvariantCulture));
            }
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single();
        span.Tags.Count.ShouldBe(20);
        span.Tags.Keys.ShouldContain("tag-0");
        span.Tags.Keys.ShouldNotContain("tag-24");
    }

    [Fact]
    public void ActivityStopped_ComparedToASpanWithACustomTag_TheNoTagCaseAllocatesLess()
    {
        var (_, subject, _, root) = Arrange();
        using var __ = subject;
        using var ___ = root;

        // Warm up: let the JIT compile both paths once before measuring.
        using (Flow.Step("Component", "Operation"))
        {
        }

        using (var warmupStep = Flow.Step("Component", "Operation"))
        {
            warmupStep.Tag("order_id", "123");
        }

        var beforeNoTag = GC.GetAllocatedBytesForCurrentThread();
        using (Flow.Step("Component", "Operation"))
        {
        }

        var noTagAllocation = GC.GetAllocatedBytesForCurrentThread() - beforeNoTag;

        var beforeWithTag = GC.GetAllocatedBytesForCurrentThread();
        using (var step = Flow.Step("Component", "Operation"))
        {
            step.Tag("order_id", "123");
        }

        var withTagAllocation = GC.GetAllocatedBytesForCurrentThread() - beforeWithTag;

        noTagAllocation.ShouldBeLessThan(withTagAllocation);
    }

    [Fact]
    public void Sample_WithNpgsqlActivityUnderAnOpenStep_DropsItAsADuplicate()
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql });
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (Flow.Step("EntityFrameworkCore", "SELECT Users", ComponentType.Database))
        {
            using var npgsqlActivity = npgsqlSource.StartActivity("postgres");
            npgsqlActivity.ShouldBeNull();
        }

        var spans = recorder.GetActiveTrace(traceId)!.Spans;
        spans.Count.ShouldBe(1);
        spans[0].Component.ShouldBe("EntityFrameworkCore");
    }

    [Fact]
    public void Sample_WithNpgsqlActivityUnderAnOpenStepAndAnotherRecordingListener_StillDropsTheDuplicate()
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql });
        using var _ = subject;
        using var __ = root;
        using var otherListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == NpgsqlActivityTagNames.SourceName,
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(otherListener);
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (Flow.Step("EntityFrameworkCore", "SELECT Users", ComponentType.Database))
        {
            using var npgsqlActivity = npgsqlSource.StartActivity("postgres");
            npgsqlActivity?.SetTag(NpgsqlActivityTagNames.LegacyStatement, "SELECT u.\"Id\" FROM \"Users\" AS u");
        }

        var spans = recorder.GetActiveTrace(traceId)!.Spans;
        spans.Count.ShouldBe(1);
        spans[0].Component.ShouldBe("EntityFrameworkCore");
    }

    [Theory]
    [InlineData("sql", "db.query.text")]
    [InlineData("db.query.text", "sql")]
    public void Sample_WithTheStatementUnderBothNames_KeepsOnlyTheSqlTagOnTheSpan(string firstTag, string secondTag)
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { CaptureSqlText = true });
        using var _ = subject;
        using var __ = root;
        const string statement = "SELECT Id FROM Orders";

        using (var step = Flow.Step("EntityFrameworkCore", "SELECT Orders", ComponentType.Database))
        {
            step.Tag(firstTag, statement);
            step.Tag(secondTag, statement);
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem();
        span.Tags["sql"].ShouldBe(statement);
        span.Tags.Keys.ShouldNotContain("db.query.text");
    }

    [Theory]
    [InlineData("EntityFrameworkCore")]
    [InlineData("SqlClient")]
    public void Sample_OfASqlStepWithTheStatementOnlyUnderDbQueryText_ShowsItAsTheSqlTag(string component)
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { CaptureSqlText = true });
        using var _ = subject;
        using var __ = root;

        using (var step = Flow.Step(component, "SELECT Orders", ComponentType.Database))
        {
            step.Tag("db.query.text", "SELECT Id FROM Orders");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem();
        span.Tags.Keys.ShouldBe(["sql"]);
        span.Tags["sql"].ShouldBe("SELECT Id FROM Orders");
    }

    [Fact]
    public void Sample_OfASqlStepWithTheStatementLongerThanTheLimits_CountsItAsOneTagAndTruncatesIt()
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions
        {
            CaptureSqlText = true,
            Limits = { MaxTagValueLength = 6, MaxTagsPerSpan = 1 },
        });
        using var _ = subject;
        using var __ = root;

        using (var step = Flow.Step("EntityFrameworkCore", "SELECT Orders", ComponentType.Database))
        {
            step.Tag("db.query.text", "SELECT Id FROM Orders");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem();
        span.Tags.Keys.ShouldBe(["sql"]);
        span.Tags["sql"].ShouldBe("SELECT");
    }

    [Theory]
    [InlineData(ComponentType.Service)]
    [InlineData(ComponentType.Database)]
    public void Sample_OfAStepOfTheUserWithTheSqlTag_KeepsOnlyThatTag(ComponentType type)
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { CaptureSqlText = true });
        using var _ = subject;
        using var __ = root;

        using (var step = Flow.Step("Billing", "Build", type))
        {
            step.Tag("sql", "mine");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem();
        span.Tags.Keys.ShouldBe(["sql"]);
        span.Tags["sql"].ShouldBe("mine");
    }

    [Theory]
    [InlineData(ComponentType.Service)]
    [InlineData(ComponentType.Database)]
    public void Sample_OfAStepOfTheUserWithTheQueryTextTag_DoesNotRenameIt(ComponentType type)
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { CaptureSqlText = true });
        using var _ = subject;
        using var __ = root;

        using (var step = Flow.Step("Billing", "Build", type))
        {
            step.Tag("db.query.text", "mine");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem();
        span.Tags.Keys.ShouldBe(["db.query.text"]);
        span.Tags["db.query.text"].ShouldBe("mine");
    }

    [Theory]
    [InlineData(ComponentType.Service)]
    [InlineData(ComponentType.Database)]
    public void Sample_OfAStepOfTheUserWithBothTagsOfDifferentValues_KeepsBoth(ComponentType type)
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { CaptureSqlText = true });
        using var _ = subject;
        using var __ = root;

        using (var step = Flow.Step("Billing", "Build", type))
        {
            step.Tag("sql", "mine-sql");
            step.Tag("db.query.text", "mine-query");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem();
        span.Tags.Count.ShouldBe(2);
        span.Tags["sql"].ShouldBe("mine-sql");
        span.Tags["db.query.text"].ShouldBe("mine-query");
    }

    [Fact]
    public void Sample_WithTheQueryTextTagAndNoSqlTag_KeepsTheTagTheUserWrote()
    {
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;

        using (var step = Flow.Step("Reports", "Build", ComponentType.Service))
        {
            step.Tag("db.query.text", "written by the user");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem();
        span.Tags["db.query.text"].ShouldBe("written by the user");
    }

    [Fact]
    public void Sample_WithNpgsqlActivityWithoutAnOpenStep_RecordsADatabaseSpan()
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql });
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (var npgsqlActivity = npgsqlSource.StartActivity("postgres"))
        {
            npgsqlActivity.ShouldNotBeNull();
            npgsqlActivity.SetTag(NpgsqlActivityTagNames.LegacyStatement, "SELECT u.\"Id\" FROM \"Users\" AS u WHERE u.\"Email\" = $1");
        }

        var spans = recorder.GetActiveTrace(traceId)!.Spans;
        spans.Count.ShouldBe(1);
        spans[0].Component.ShouldBe("Npgsql");
        spans[0].Operation.ShouldBe("SELECT Users");
        spans[0].Type.ShouldBe(ComponentType.Database);
        spans[0].Tags.Keys.ShouldNotContain("sql");
    }

    [Theory]
    [InlineData("postgresql", "db.query.text", "SELECT Users")]
    [InlineData("postgres", "db.statement", "SELECT Users")]
    [InlineData("CONNECT custom", "db.query.text", "SELECT Users")]
    [InlineData("CONNECT custom", "db.statement", "SELECT Users")]
    public void ActivityStopped_WithNpgsqlCommandText_RecordsTheCommandWhateverItsNameAndConvention(string activityName, string textTag, string expectedOperation)
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql });
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (var npgsqlActivity = npgsqlSource.StartActivity(activityName))
        {
            npgsqlActivity.ShouldNotBeNull();
            npgsqlActivity.SetTag(textTag, "SELECT u.\"Id\" FROM \"Users\" AS u");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem();
        span.Component.ShouldBe("Npgsql");
        span.Operation.ShouldBe(expectedOperation);
        span.Status.ShouldBe(FlowStatus.Success);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActivityStopped_WithNpgsqlCommandNamedLikeAConnectionOpen_KeepsTheStartDurationParentAndOutcomeOfTheActivity(bool fails)
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql });
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);
        var startedTwoSecondsAgo = DateTime.UtcNow.AddSeconds(-2);
        DateTime activityStart;

        using (Flow.Step("OrderRepository", "Find", ComponentType.Repository))
        {
            using var npgsqlActivity = npgsqlSource.StartActivity("CONNECT custom");
            npgsqlActivity.ShouldNotBeNull();
            npgsqlActivity.SetStartTime(startedTwoSecondsAgo);
            activityStart = npgsqlActivity.StartTimeUtc;
            npgsqlActivity.SetTag(NpgsqlActivityTagNames.QueryText, "SELECT u.\"Id\" FROM \"Users\" AS u");
            if (fails)
            {
                npgsqlActivity.SetStatus(ActivityStatusCode.Error, "relation \"Users\" does not exist");
            }
        }

        var spans = recorder.GetActiveTrace(traceId)!.Spans;
        var repository = spans.Single(span => span.Type == ComponentType.Repository);
        var command = spans.Single(span => span.Component == "Npgsql");
        command.StartedAt.ShouldBe(activityStart);
        command.DurationMicros.ShouldNotBeNull().ShouldBeGreaterThanOrEqualTo(2_000_000);
        (command.EndedAt!.Value - command.StartedAt).TotalMicroseconds.ShouldBe(command.DurationMicros.Value, tolerance: 1);
        command.ParentSpanId.ShouldBe(repository.SpanId);
        command.Sequence.ShouldBeGreaterThan(repository.Sequence);
        command.Status.ShouldBe(fails ? FlowStatus.Error : FlowStatus.Success);
        command.IsErrorOrigin.ShouldBe(fails);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActivityStopped_WithNpgsqlConnectionOpen_RecordsNoSpanEvenWhenItFails(bool fails)
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql });
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (var npgsqlActivity = npgsqlSource.StartActivity("CONNECT postgres"))
        {
            npgsqlActivity.ShouldNotBeNull();
            npgsqlActivity.SetTag("db.system.name", "postgresql");
            if (fails)
            {
                npgsqlActivity.SetStatus(ActivityStatusCode.Error);
                npgsqlActivity.SetTag("error.type", "28P01");
            }
        }

        recorder.GetActiveTrace(traceId)!.Spans.ShouldBeEmpty();
    }

    [Fact]
    public void ActivityStopped_WithNpgsqlActivityWithoutTextUnderTheDriverName_StaysAGenericSqlCommand()
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql });
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (npgsqlSource.StartActivity("postgresql"))
        {
        }

        recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem().Operation.ShouldBe("SQL command");
    }

    [Fact]
    public void ActivityStopped_WithNpgsqlActivityAndCaptureSqlText_RecordsTheCommandTextAsATag()
    {
        const string statement = "SELECT u.\"Id\" FROM \"Users\" AS u WHERE u.\"Email\" = $1";
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions
        {
            ExternalSources = ExternalActivitySource.Npgsql,
            CaptureSqlText = true,
        });
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (var npgsqlActivity = npgsqlSource.StartActivity("postgres"))
        {
            npgsqlActivity!.SetTag(NpgsqlActivityTagNames.LegacyStatement, statement);
            npgsqlActivity.SetTag("db.connection_string", "Host=127.0.0.1;Port=5432;Database=app;Username=postgres");
            npgsqlActivity.SetTag("db.user", "postgres");
            npgsqlActivity.SetTag("net.peer.ip", "127.0.0.1");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single();
        span.Tags["sql"].ShouldBe(statement);
        span.Tags.Keys.ShouldBe(["sql"]);
    }

    [Fact]
    public void ActivityStopped_WithAHugeNpgsqlCommand_CutsTheCapturedTextToTheTagLimit()
    {
        var options = new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql, CaptureSqlText = true };
        options.Limits.MaxTagValueLength = 100;
        var (recorder, subject, traceId, root) = Arrange(options);
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (var npgsqlActivity = npgsqlSource.StartActivity("postgresql"))
        {
            npgsqlActivity!.SetTag(NpgsqlActivityTagNames.LegacyStatement, $"SELECT '{new string('x', 1_000_000)}'");
        }

        recorder.GetActiveTrace(traceId)!.Spans.Single().Tags["sql"].Length.ShouldBe(100);
    }

    [Fact]
    public void ActivityStopped_WithFailedNpgsqlActivity_MarksTheSpanAsTheErrorOrigin()
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql });
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (var npgsqlActivity = npgsqlSource.StartActivity("postgres"))
        {
            npgsqlActivity!.SetTag(NpgsqlActivityTagNames.LegacyStatement, "SELECT * FROM \"Missing\"");
            npgsqlActivity.SetStatus(ActivityStatusCode.Error, "relation \"Missing\" does not exist");
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single();
        span.Status.ShouldBe(FlowStatus.Error);
        span.IsErrorOrigin.ShouldBeTrue();
        span.ErrorMessage.ShouldBe("relation \"Missing\" does not exist");
    }

    [Fact]
    public void ActivityStopped_WithFailedNpgsqlActivityUsingTheLegacyConvention_MarksTheSpanAsTheErrorOrigin()
    {
        var (recorder, subject, traceId, root) = Arrange(new NetApiFlowOptions { ExternalSources = ExternalActivitySource.Npgsql });
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (var npgsqlActivity = npgsqlSource.StartActivity("postgres"))
        {
            npgsqlActivity!.SetTag(NpgsqlActivityTagNames.LegacyStatement, "SELECT * FROM \"Missing\"");
            npgsqlActivity.SetTag("otel.status_code", "ERROR");
            npgsqlActivity.SetTag("otel.status_description", "42P01");
            npgsqlActivity.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection
            {
                ["exception.type"] = "Npgsql.PostgresException",
                ["exception.message"] = "42P01: relation \"Missing\" does not exist",
                ["exception.stacktrace"] = "at Npgsql.Internal.NpgsqlConnector.ReadMessageLong(...)",
            }));
        }

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single();
        span.Status.ShouldBe(FlowStatus.Error);
        span.IsErrorOrigin.ShouldBeTrue();
        span.ErrorType.ShouldBe("Npgsql.PostgresException");
        span.ErrorMessage.ShouldBe("42P01: relation \"Missing\" does not exist");
    }

    [Fact]
    public void ActivityStarted_WithDefaultExternalSources_DoesNotObserveNpgsqlActivity()
    {
        var (recorder, subject, traceId, root) = Arrange();
        using var _ = subject;
        using var __ = root;
        using var npgsqlSource = new ActivitySource(NpgsqlActivityTagNames.SourceName);

        using (npgsqlSource.StartActivity("postgres"))
        {
        }

        recorder.GetActiveTrace(traceId)!.Spans.ShouldBeEmpty();
    }
}
