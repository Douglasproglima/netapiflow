public enum Address
{
    Root,
    PathBase,
    RoutingThenPathBase,
    PathBaseThenRouting,
    Proxy,
    Group,
}

public enum Access
{
    Open,
    Cookie,
    CookieWriter,
    CookieReadOnly,
    JwtReadOnly,
}

public enum Storage
{
    Memory,
    PostgreSql,
    SqlServer,
}

public sealed record MatrixRow(Address Address, Access Access, Storage Storage, string ConnectionString, string TablePrefix, string JwtKey)
{
    public const string PathPrefix = "/shop";
    public const string GroupPrefix = "/tools";

    public bool SignsInWithCookie => Access is Access.Cookie or Access.CookieWriter or Access.CookieReadOnly;

    public bool OnlyReads => Access is Access.CookieReadOnly or Access.JwtReadOnly;

    public bool HasWritePolicy => OnlyReads || Access is Access.CookieWriter;

    public static MatrixRow FromEnvironment() => new(
        Enum.Parse<Address>(Read("MATRIX_ADDRESS")),
        Enum.Parse<Access>(Read("MATRIX_ACCESS")),
        Enum.Parse<Storage>(Read("MATRIX_STORAGE")),
        Read("MATRIX_CONNECTION_STRING", string.Empty),
        Read("MATRIX_TABLE_PREFIX", "netapiflow_"),
        Read("MATRIX_JWT_KEY", string.Empty));

    private static string Read(string name, string? fallback = null) =>
        Environment.GetEnvironmentVariable(name) ?? fallback ?? throw new InvalidOperationException($"Set {name}.");
}
