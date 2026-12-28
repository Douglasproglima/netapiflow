namespace NetApiFlow.Instrumentation;

internal static class SqlTagNames
{
    public const string CapturedStatement = "sql";
    public const string QueryText = "db.query.text";
    public const string EntityFrameworkCoreComponent = "EntityFrameworkCore";

    public static void TagWithTheStatement(FlowStep step, string statement) => step.Tag(QueryText, statement);
}
