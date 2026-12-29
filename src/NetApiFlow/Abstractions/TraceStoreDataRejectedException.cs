namespace NetApiFlow;

/// <summary>
/// Thrown by a trace store when the database refuses the data of one trace, such as a value longer than its column. NetApiFlow
/// discards that trace, counts it in <c>netapiflow.persistence.failures</c> and saves the next ones normally, without the pause
/// it makes when the database fails. A storage written by someone else can throw it to get the same behavior.
/// </summary>
public sealed class TraceStoreDataRejectedException : Exception
{
    private const string MessageForTheUser = "The trace storage refused the data of one trace. The InnerException has the error of the database. That trace is discarded, and the next ones are saved normally.";

    /// <summary>Creates the exception for a database error that refuses the data of one trace.</summary>
    /// <param name="inner">The error of the database.</param>
    public TraceStoreDataRejectedException(Exception inner)
        : base(MessageForTheUser, inner)
    {
    }
}
