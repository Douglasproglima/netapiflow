namespace NetApiFlow.Storage;

internal static class ColumnText
{
    public static string CutTo(string value, int columnLength)
    {
        if (value.Length <= columnLength)
        {
            return value;
        }

        var length = char.IsHighSurrogate(value[columnLength - 1]) ? columnLength - 1 : columnLength;
        return value[..length];
    }
}
