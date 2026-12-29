namespace NetApiFlow.Storage;

internal static class ColumnText
{
    public static string CutTo(string value, int columnLength) => value.Length <= columnLength ? value : value[..columnLength];
}
