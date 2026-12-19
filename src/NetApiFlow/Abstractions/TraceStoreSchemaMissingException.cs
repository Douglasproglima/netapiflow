namespace NetApiFlow;

/// <summary>
/// Thrown by a trace store when the tables it reads and writes do not exist. The dashboard answers it with a 503 and the
/// MCP tools with an error that carries <see cref="MessageForTheUser"/>. A storage written by someone else can throw it to
/// get the same answers.
/// </summary>
public sealed class TraceStoreSchemaMissingException : Exception
{
    /// <summary>The key of <see cref="Exception.Data"/> that is set to <see langword="true"/> on every instance, for code that cannot reference this type.</summary>
    public const string DataKey = "netapiflow.schema-missing";

    /// <summary>The <c>type</c> of the problem details that the dashboard REST API answers with.</summary>
    public const string ProblemType = "urn:netapiflow:problem:storage-schema-missing";

    /// <summary>The sentence that tells the reader what to do about the missing tables.</summary>
    public const string MessageForTheUser =
        "The trace storage has no tables yet. Turn on AutoCreateSchema, or run the schema script of the storage, as the README of the storage explains.";

    /// <summary>Creates the exception for a database error that says the tables are missing.</summary>
    /// <param name="inner">The error of the database.</param>
    public TraceStoreSchemaMissingException(Exception inner)
        : base(MessageForTheUser, inner)
    {
        Data[DataKey] = true;
    }
}
