namespace NetApiFlow.Instrumentation;

internal static class SqlTagNames
{
    public const string CapturedStatement = "sql";
    public const string QueryText = "db.query.text";

    public static void TagWithTheStatement(FlowStep step, string statement)
    {
        step.Tag(CapturedStatement, statement);
        step.Tag(QueryText, statement);
    }
}
