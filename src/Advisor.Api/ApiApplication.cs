namespace Advisor.Api;

public static class ApiApplication
{
    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var app = builder.Build();

        app.MapGet("/health", () => new HealthResponse("ok", "Advisor.Api"));

        return app;
    }
}
