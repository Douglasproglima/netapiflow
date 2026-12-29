public static class OpenApiDocument
{
#if NET10_0_OR_GREATER
    public const string Path = "/openapi/v1.json";

    public static void Add(IServiceCollection services) => services.AddOpenApi();

    public static void Map(WebApplication app) => app.MapOpenApi();
#else
    public const string Path = "/swagger/v1/swagger.json";

    public static void Add(IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
    }

    public static void Map(WebApplication app) => app.UseSwagger();
#endif
}
