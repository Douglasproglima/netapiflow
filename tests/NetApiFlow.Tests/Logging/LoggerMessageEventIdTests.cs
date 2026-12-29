using Shouldly;

namespace NetApiFlow.Tests.Logging;

public sealed class LoggerMessageEventIdTests
{
    private static readonly LogEventPair[] PublishedPairs =
    [
        new("EndpointMatchedListenerWarmupHostedService.cs", 13747146, "StartFailed"),
        new("FlowAuthorizationFilterListenerWarmupHostedService.cs", 13747146, "StartFailed"),
        new("RoutingFailureListenerWarmupHostedService.cs", 13747146, "StartFailed"),
        new("SqlClientCommandListenerWarmupHostedService.cs", 13747146, "StartFailed"),
        new("FlowEventPublisher.cs", 585369333, "ListenerThrew"),
        new("EndpointMatchedListener.cs", 1506321729, "EventProcessingFailed"),
        new("FlowActivityListener.cs", 161965631, "RecordingFailed"),
        new("FlowActivityListener.cs", 849780006, "AnotherListenerThrew"),
        new("FlowAuthorizationFilterListener.cs", 1506321729, "EventProcessingFailed"),
        new("HttpClientActivityTagBackfill.cs", 1057794506, "BackfillFailed"),
        new("NullStepArgumentLog.cs", 1153016751, "NullStepArgument"),
        new("NullStepArgumentLog.cs", 1789498507, "NullTagArgument"),
        new("NullStepArgumentLog.cs", 327040269, "NullErrorArgument"),
        new("RoutingFailureListener.cs", 1358002453, "PublishingFailed"),
        new("SqlClientCommandListener.cs", 1506321729, "EventProcessingFailed"),
        new("SqlClientCommandListener.cs", 1212360954, "PayloadNotReadable"),
        new("FlowConventionWarningHostedService.cs", 1863707835, "RegisteredAfter"),
        new("FlowConventionWarningHostedService.cs", 1638117938, "RegisteredByFactory"),
        new("FlowConventionWarningHostedService.cs", 1528224035, "ScanFailed"),
        new("FlowConventionWarningHostedService.cs", 1402885173, "ProxyNotSupported"),
        new("FlowControllerActionFilter.cs", 873214905, "AnsweredStatusUnreadable"),
        new("LateDatabaseErrors.cs", 873214907, "LateDatabaseErrorNotRecorded"),
        new("OtlpTracesVariables.cs", 873214906, "UnreadableTracesVariable"),
        new("NetApiFlowMiddleware.cs", 1607516680, "TracingFailed"),
        new("RequestTracingDecider.cs", 508543358, "DecisionFailed"),
        new("PersistenceWriter.cs", 1941912773, "PersistenceFailed"),
        new("PersistenceWriter.cs", 693025987, "PersistenceSuspended"),
        new("PersistenceWriter.cs", 1471619021, "PersistenceFailureDetail"),
        new("PersistenceWriter.cs", 871829371, "PersistenceRecovered"),
        new("PersistenceWriter.cs", 1287364519, "PersistenceRejected"),
        new("PersistenceWriter.cs", 686044111, "NotSavedAtShutdown"),
        new("PersistenceWriter.cs", 552291421, "QueueDiscardedAtDisposal"),
        new("RetentionService.cs", 222983440, "RetentionFailed"),
        new("DashboardWriteAccess.cs", 1893451027, "WritePolicyNotDeclared"),
        new("DashboardWriteAccess.cs", 1368204917, "WriteCheckFailed"),
        new("SpanMedianReader.cs", 2061384529, "SpanMedianUnavailable"),
        new("DashboardFallbackPolicyWarning.cs", 1166760198, "DashboardWouldBeChallenged"),
        new("DashboardFallbackPolicyWarning.cs", 1104412306, "CheckFailed"),
        new("DashboardIndexHtmlCache.cs", 1526887645, "BaseTagNotFound"),
        new("NetApiFlowMcpStartupCheck.cs", 594443438, "ToolsUnavailable"),
        new("NetApiFlowMcpStartupCheck.cs", 2094517675, "ToolNameTaken"),
        new("NetApiFlowMcpStartupCheck.cs", 1831437267, "CouldNotCheck"),
        new("CoreVersionCheck.cs", 1432906631, "CoreVersionDiffers"),
        new("MediatRRegistrationCheck.cs", 1749263018, "AddNetApiFlowMediatRMissing"),
        new("MediatRRegistrationCheck.cs", 1104412306, "CheckFailed"),
        new("PostgreSqlSchemaVerifier.cs", 1104412306, "CheckFailed"),
        new("PostgreSqlSchemaVerifier.cs", 321449974, "SchemaMissing"),
        new("SqlServerSchemaVerifier.cs", 1104412306, "CheckFailed"),
        new("SqlServerSchemaVerifier.cs", 321449974, "SchemaMissing"),
        new("SamplingWhenNobodyDecides.cs", 1729384650, "ExportingEveryTracedRequest"),
        new("SamplingWhenNobodyDecides.cs", 1729384651, "SamplingFailed"),
    ];

    [Fact]
    public void EveryLoggerMessageInSrc_DeclaresItsEventIdAndEventNameAsLiterals()
    {
        var declarations = LoggerMessageDeclaration.FindAllIn(SourceFolder());

        declarations.ShouldNotBeEmpty();
        declarations
            .Where(declaration => declaration.EventId is null || declaration.EventName is null)
            .Select(declaration => $"{declaration.FileName}: {declaration.MethodName}")
            .ShouldBeEmpty(
                "Each [LoggerMessage] needs EventId = <integer> and EventName = \"<text>\", written as literals. Without them the generator "
                + "derives both from the method name, and a rename changes the pair that users filter and alert on. A nameof() does the same.");
    }

    [Fact]
    public void EveryLoggerMessageInSrc_KeepsTheEventIdAndEventNameAlreadyPublished()
    {
        var pairs = LoggerMessageDeclaration.FindAllIn(SourceFolder())
            .Select(declaration => new LogEventPair(declaration.FileName, declaration.EventId, declaration.EventName));

        pairs.ShouldBe(PublishedPairs, ignoreOrder: true);
    }

    private static string SourceFolder() => Path.Combine(RepositoryFolder.Root(), "src");

    private sealed record LogEventPair(string FileName, int? EventId, string? EventName);
}
