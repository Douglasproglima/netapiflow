namespace NetApiFlow.Storage;

internal sealed class TraceStoreSchemaMissingException : Exception
{
    public const string DataKey = "netapiflow.schema-missing";
    public const string ProblemType = "urn:netapiflow:problem:storage-schema-missing";
    public const string MessageForTheUser =
        "The trace storage has no tables yet. Run the schema.sql of the storage package against the database, or leave AutoCreateSchema on.";

    public TraceStoreSchemaMissingException(Exception inner)
        : base(MessageForTheUser, inner)
    {
        Data[DataKey] = true;
    }
}
