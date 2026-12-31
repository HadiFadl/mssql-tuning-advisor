using System.Globalization;
using Microsoft.Extensions.Options;

namespace Advisor.Api;

internal static class ApiEndpoints
{
    public static void MapDemoEndpoints(WebApplication app, string openApiJson)
    {
        app.MapGet("/openapi/v1.json", (HttpContext context) =>
        {
            var invalid = ValidateReadRequest(context.Request);
            return invalid ?? Results.Text(openApiJson, "application/json; charset=utf-8");
        });

        app.MapGet("/v1/analyses/demo", (
            HttpContext context,
            IOptions<DemoOptions> options,
            DemoDataService data) =>
        {
            if (!options.Value.Enabled)
            {
                return DemoDisabled();
            }

            var invalid = ValidateReadRequest(context.Request);
            if (invalid is not null)
            {
                return invalid;
            }

            return Results.Json(DemoResponseMapper.MapAnalysis(data.GetSnapshot()));
        });

        app.MapGet("/v1/analyses/demo/queries", (
            HttpContext context,
            IOptions<DemoOptions> options,
            DemoDataService data) =>
        {
            if (!options.Value.Enabled)
            {
                return DemoDisabled();
            }

            var invalid = ValidateReadRequest(context.Request);
            if (invalid is not null)
            {
                return invalid;
            }

            return Results.Json(DemoResponseMapper.MapRankedQueries(data.GetSnapshot()));
        });

        app.MapGet("/v1/analyses/demo/queries/{id}", (
            string id,
            HttpContext context,
            IOptions<DemoOptions> options,
            DemoDataService data) =>
        {
            if (!options.Value.Enabled)
            {
                return DemoDisabled();
            }

            var invalid = ValidateReadRequest(context.Request);
            if (invalid is not null)
            {
                return invalid;
            }

            if (!TryParseQueryId(id, out var queryId))
            {
                return ApiResults.Error(
                    StatusCodes.Status400BadRequest,
                    "invalid_query_id",
                    "The query id must be a positive integer.");
            }

            var snapshot = data.GetSnapshot();
            var summary = snapshot.Analysis.FindQuery(queryId);
            return summary is null
                ? QueryNotFound()
                : Results.Json(DemoResponseMapper.MapQueryDetail(snapshot, summary));
        });

        app.MapGet("/v1/queries/{id}/history", (
            string id,
            HttpContext context,
            IOptions<DemoOptions> options,
            DemoDataService data) =>
        {
            if (!options.Value.Enabled)
            {
                return DemoDisabled();
            }

            var invalid = ValidateReadRequest(context.Request);
            if (invalid is not null)
            {
                return invalid;
            }

            if (!TryParseQueryId(id, out var queryId))
            {
                return ApiResults.Error(
                    StatusCodes.Status400BadRequest,
                    "invalid_query_id",
                    "The query id must be a positive integer.");
            }

            var snapshot = data.GetSnapshot();
            var summary = snapshot.Analysis.FindQuery(queryId);
            return summary is null
                ? QueryNotFound()
                : Results.Json(DemoResponseMapper.MapQueryHistory(snapshot, summary));
        });

        app.MapGet("/v1/analyses/demo/findings", (
            HttpContext context,
            IOptions<DemoOptions> options,
            DemoDataService data) =>
        {
            if (!options.Value.Enabled)
            {
                return DemoDisabled();
            }

            var invalid = ValidateReadRequest(context.Request);
            if (invalid is not null)
            {
                return invalid;
            }

            return Results.Json(DemoResponseMapper.MapFindings(data.GetSnapshot()));
        });

        app.MapGet("/v1/findings/{id}", (
            string id,
            HttpContext context,
            IOptions<DemoOptions> options,
            DemoDataService data) =>
        {
            if (!options.Value.Enabled)
            {
                return DemoDisabled();
            }

            var invalid = ValidateReadRequest(context.Request);
            if (invalid is not null)
            {
                return invalid;
            }

            if (!IsValidFindingId(id))
            {
                return InvalidFindingId();
            }

            return data.GetSnapshot().FindingsById.TryGetValue(id, out var finding)
                ? Results.Json(finding.Finding)
                : FindingNotFound();
        });

        app.MapGet("/v1/findings/{id}/evidence", (
            string id,
            HttpContext context,
            IOptions<DemoOptions> options,
            DemoDataService data) =>
        {
            if (!options.Value.Enabled)
            {
                return DemoDisabled();
            }

            var invalid = ValidateReadRequest(context.Request);
            if (invalid is not null)
            {
                return invalid;
            }

            if (!IsValidFindingId(id))
            {
                return InvalidFindingId();
            }

            return data.GetSnapshot().FindingsById.TryGetValue(id, out var finding)
                ? Results.Json(DemoResponseMapper.MapEvidence(finding))
                : FindingNotFound();
        });

        app.MapGet("/v1/findings/{id}/recommendation", (
            string id,
            HttpContext context,
            IOptions<DemoOptions> options,
            DemoDataService data) =>
        {
            if (!options.Value.Enabled)
            {
                return DemoDisabled();
            }

            var invalid = ValidateReadRequest(context.Request);
            if (invalid is not null)
            {
                return invalid;
            }

            if (!IsValidFindingId(id))
            {
                return InvalidFindingId();
            }

            return data.GetSnapshot().FindingsById.TryGetValue(id, out var finding)
                ? Results.Json(DemoResponseMapper.MapRecommendation(finding))
                : FindingNotFound();
        });
    }

    internal static IResult DemoDisabled() =>
        ApiResults.Error(
            StatusCodes.Status404NotFound,
            "demo_disabled",
            "Demo mode is disabled for this service.");

    private static IResult? ValidateReadRequest(HttpRequest request)
    {
        if (request.QueryString.HasValue
            || request.ContentLength is > 0
            || request.Headers.ContainsKey("Transfer-Encoding"))
        {
            return ApiResults.Error(
                StatusCodes.Status400BadRequest,
                "invalid_request",
                "Demo review endpoints accept GET requests without query parameters or a request body.");
        }

        return null;
    }

    private static bool TryParseQueryId(string raw, out long queryId) =>
        long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out queryId)
        && queryId > 0;

    private static bool IsValidFindingId(string id) =>
        !string.IsNullOrWhiteSpace(id)
        && id.Length <= 256
        && !id.Any(char.IsControl);

    private static IResult QueryNotFound() =>
        ApiResults.Error(
            StatusCodes.Status404NotFound,
            "query_not_found",
            "The requested synthetic query was not found in demo mode.");

    private static IResult FindingNotFound() =>
        ApiResults.Error(
            StatusCodes.Status404NotFound,
            "finding_not_found",
            "The requested synthetic finding was not found in demo mode.");

    private static IResult InvalidFindingId() =>
        ApiResults.Error(
            StatusCodes.Status400BadRequest,
            "invalid_finding_id",
            "The finding id is not valid.");
}

internal static class ApiResults
{
    public static IResult Error(int status, string code, string message) =>
        Results.Json(
            new ApiErrorResponse(new ApiError(code, message, status)),
            contentType: "application/json; charset=utf-8",
            statusCode: status);
}
