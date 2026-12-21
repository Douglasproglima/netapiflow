using Microsoft.AspNetCore.Http;

namespace NetApiFlow.Dashboard.Endpoints;

internal static class DashboardProblems
{
    private const int MaxEchoedLength = 80;

    public const string DateExample = "2026-12-19T10:00:00Z";

    public static IResult BadRequest(string detail) => Results.Problem(detail: detail, statusCode: StatusCodes.Status400BadRequest);

    public static IResult NotFound(string detail) => Results.Problem(detail: detail, statusCode: StatusCodes.Status404NotFound);

    public static IResult MethodAndRouteRequired() =>
        BadRequest("method and route are required. For example: ?method=GET&route=/api/orders/{id}.");

    public static IResult FromAndToRequired() =>
        BadRequest("from and to are required, as ISO 8601 dates and times. For example: ?from=2026-12-01T00:00:00Z&to=2026-12-31T00:00:00Z.");

    public static IResult BeforeNotADate() =>
        BadRequest($"before must be an ISO 8601 date and time, for example {DateExample}.");

    public static IResult PageTooSmall(int page) => BadRequest($"page must be 1 or greater (was {page}).");

    public static IResult PageSizeOutOfRange(int pageSize) => BadRequest($"pageSize must be between 1 and 200 (was {pageSize}).");

    public static IResult NotValid(string name, string value, string expectation) =>
        BadRequest($"'{Echo(value)}' is not a valid {name}. {name} must be {expectation}.");

    public static IResult NotJson() =>
        Results.Problem(
            detail: "Send the body as JSON, with Content-Type: application/json, for example {\"label\":\"v1.2.3\"}.",
            statusCode: StatusCodes.Status415UnsupportedMediaType);

    public static IResult MalformedJson() =>
        BadRequest("The body is not valid JSON. Send an object such as {\"label\":\"v1.2.3\"}.");

    public static IResult LabelRequired() =>
        BadRequest("label is required and must not be blank. Send an object such as {\"label\":\"v1.2.3\"}.");

    public static IResult TraceNotFound(string traceId) =>
        NotFound($"There is no trace with id '{Echo(traceId)}'. It may have been removed by the retention, or never recorded.");

    public static IResult SpanNotFound(string traceId, string spanId) =>
        NotFound($"The trace '{Echo(traceId)}' has no span '{Echo(spanId)}'.");

    public static IResult ApiRouteNotFound() =>
        NotFound("There is no such route in the dashboard API. Check the path and the method.");

    public static IResult BearerTokenRequired() =>
        BadRequest("Send the token in the Authorization header, as: Authorization: Bearer <token>.");

    public static IResult TokenNotAccepted() =>
        Results.Problem(
            detail: "The token was not accepted, or it has already expired. Send a token that is still valid.",
            statusCode: StatusCodes.Status401Unauthorized);

    public static IResult TooManyStreamClients(int limit) =>
        Results.Problem(
            detail: $"The dashboard already has {limit} clients connected, which is the limit set by Limits.MaxSseClients. Close another tab and try again.",
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static string Echo(string value) =>
        new(value.Take(MaxEchoedLength).Select(character => char.IsControl(character) ? '?' : character).ToArray());
}
