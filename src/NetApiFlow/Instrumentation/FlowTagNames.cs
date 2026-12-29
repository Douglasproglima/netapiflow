namespace NetApiFlow.Instrumentation;

/// <summary>Reserved <see cref="System.Diagnostics.Activity"/> tag names used to carry structural span data.</summary>
internal static class FlowTagNames
{
    public const string ReservedPrefix = "netapiflow.";
    public const string Component = "netapiflow.component";
    public const string Operation = "netapiflow.operation";
    public const string ComponentType = "netapiflow.type";
    public const string ErrorType = "netapiflow.error.type";
    public const string ErrorMessage = "netapiflow.error.message";
    public const string ErrorOrigin = "netapiflow.error.origin";
    public const string ErrorIsCancellation = "netapiflow.error.cancellation";
    public const string TraceId = "netapiflow.trace_id";
    public const string ErrorStaysInTheStep = "netapiflow.error.stays_in_the_step";
}
