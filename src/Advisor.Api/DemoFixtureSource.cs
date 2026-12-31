using System.Reflection;
using Microsoft.Extensions.Options;

namespace Advisor.Api;

/// <summary>Server-side synthetic fixture bundle supplied to the API. Never populated from client input.</summary>
public sealed record DemoFixture(string WorkloadJson, string? DiagnosticCaseJson);

public interface IDemoFixtureSource
{
    DemoFixture Load();
}

/// <summary>
/// Loads one of the two fixed synthetic fixture pairs embedded in the API assembly.
/// Clients cannot select files, paths or URLs.
/// </summary>
public sealed class EmbeddedDemoFixtureSource : IDemoFixtureSource
{
    private const string ResourcePrefix = "Advisor.Api.Fixtures.";
    private const string RawFixture = "orders.json";
    private const string AggregatedFixture = "interval_totals.json";
    private const string DiagnosticCaseFixture = "diagnostic_case_q42.json";

    private readonly string _fixture;

    public EmbeddedDemoFixtureSource(IOptions<DemoOptions> options)
    {
        var fixture = options.Value.Fixture?.Trim().ToLowerInvariant();
        _fixture = fixture switch
        {
            "raw" or "raw_microseconds" => "raw",
            "aggregated" or "aggregated_milliseconds" => "aggregated",
            _ => throw new InvalidOperationException("Unsupported demo fixture selection."),
        };
    }

    public DemoFixture Load() =>
        _fixture == "raw"
            ? new DemoFixture(ReadResource(RawFixture), ReadResource(DiagnosticCaseFixture))
            : new DemoFixture(ReadResource(AggregatedFixture), ReadResource(DiagnosticCaseFixture));

    private static string ReadResource(string name)
    {
        var assembly = typeof(EmbeddedDemoFixtureSource).Assembly;
        var resourceName = ResourcePrefix + name;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("The configured synthetic fixture is not available.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

public static class EmbeddedOpenApiDocument
{
    private const string ResourceName = "Advisor.Api.OpenApi.advisor-api.v1.json";

    public static string Load()
    {
        var assembly = typeof(EmbeddedOpenApiDocument).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The versioned API description is not available.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
