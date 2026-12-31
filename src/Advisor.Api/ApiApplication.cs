using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace Advisor.Api;

public static class ApiApplication
{
    public static WebApplication Build(string[] args, Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        EnsureLoopbackBinding(builder.Configuration);

        builder.Services.Configure<DemoOptions>(
            builder.Configuration.GetSection(DemoOptions.SectionName));
        builder.Services.AddSingleton<IDemoFixtureSource, EmbeddedDemoFixtureSource>();
        builder.Services.AddSingleton<DemoDataService>();
        var openApiJson = EmbeddedOpenApiDocument.Load();
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            ApplySecurityHeaders(context.Response);
            try
            {
                await next();
            }
            catch (Exception exception)
            {
                var logger = context.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("Advisor.Api");
                logger.LogError("Unhandled API error of type {ErrorType}.", exception.GetType().Name);
                if (!context.Response.HasStarted)
                {
                    context.Response.Clear();
                    ApplySecurityHeaders(context.Response);
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.WriteAsJsonAsync(
                        new ApiErrorResponse(new ApiError(
                            "internal_error",
                            "The service could not process the request.",
                            StatusCodes.Status500InternalServerError)));
                }
            }
        });
        app.UseStatusCodePages(async statusContext =>
        {
            var response = statusContext.HttpContext.Response;
            if (response.HasStarted || response.ContentLength.HasValue || response.ContentType is not null)
            {
                return;
            }

            var status = response.StatusCode;
            var (code, message) = status switch
            {
                StatusCodes.Status404NotFound => ("not_found", "The requested resource was not found."),
                StatusCodes.Status405MethodNotAllowed => ("method_not_allowed", "Only GET is supported for advisor review endpoints."),
                _ => ("request_failed", "The request could not be completed."),
            };
            response.ContentType = "application/json; charset=utf-8";
            await response.WriteAsJsonAsync(
                new ApiErrorResponse(new ApiError(code, message, status)));
        });

        app.MapGet("/health", () => new HealthResponse("ok", "Advisor.Api"));
        ApiEndpoints.MapDemoEndpoints(app, openApiJson);

        return app;
    }

    private static void ApplySecurityHeaders(HttpResponse response)
    {
        response.Headers.CacheControl = "no-store";
        response.Headers.XContentTypeOptions = "nosniff";
    }

    private static void EnsureLoopbackBinding(IConfiguration configuration)
    {
        var candidates = new List<string>();
        var configuredUrls = configuration["urls"]
            ?? configuration[WebHostDefaults.ServerUrlsKey];
        if (!string.IsNullOrWhiteSpace(configuredUrls))
        {
            candidates.AddRange(configuredUrls.Split(
                ';',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        foreach (var endpoint in configuration.GetSection("Kestrel:Endpoints").GetChildren())
        {
            var url = endpoint["Url"];
            if (!string.IsNullOrWhiteSpace(url))
            {
                candidates.Add(url);
            }
        }

        if (!string.IsNullOrWhiteSpace(configuration["HTTP_PORTS"])
            || !string.IsNullOrWhiteSpace(configuration["HTTPS_PORTS"]))
        {
            throw new InvalidOperationException(
                "Advisor.Api demo mode must bind only to loopback addresses.");
        }

        foreach (var candidate in candidates)
        {
            if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https")
                || !uri.IsLoopback)
            {
                throw new InvalidOperationException(
                    "Advisor.Api demo mode must bind only to loopback addresses.");
            }
        }
    }
}
