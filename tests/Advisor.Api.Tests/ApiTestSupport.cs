using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Advisor.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Advisor.Api.Tests;

internal static class ApiTestData
{
    public static string Root { get; } = FindRepositoryRoot();

    public static string ReadText(string relativePath) =>
        File.ReadAllText(Path.Combine(Root, relativePath));

    public static string RawWorkload() => ReadText("reference/fixtures/orders.json");

    public static string AggregatedWorkload() => ReadText("fixtures/interval_totals.json");

    public static string DiagnosticCaseQ42() => ReadText("fixtures/diagnostic_case_q42.json");

    public static string FindingSchema() => ReadText("reference/contracts/finding.schema.json");

    public static string OpenApiDocument() => ReadText("docs/openapi/advisor-api.v1.json");

    public static JsonNode RawWorkloadNode() =>
        JsonNode.Parse(RawWorkload()) ?? throw new InvalidOperationException("Raw fixture could not be parsed.");

    public static string MutateRaw(Action<JsonNode> mutate)
    {
        var node = RawWorkloadNode();
        mutate(node);
        return node.ToJsonString();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Advisor.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root from the test output directory.");
    }
}

internal sealed class StaticDemoFixtureSource : IDemoFixtureSource
{
    private readonly DemoFixture _fixture;

    public StaticDemoFixtureSource(string workloadJson, string? diagnosticCaseJson = null)
    {
        _fixture = new DemoFixture(workloadJson, diagnosticCaseJson);
    }

    public int LoadCount { get; private set; }

    public DemoFixture Load()
    {
        LoadCount++;
        return _fixture;
    }
}

internal sealed class DemoApiTestServer : IAsyncDisposable
{
    private DemoApiTestServer(WebApplication app, HttpClient client)
    {
        App = app;
        Client = client;
    }

    public WebApplication App { get; }

    public HttpClient Client { get; }

    public static async Task<DemoApiTestServer> StartAsync(
        Action<IServiceCollection>? configureServices = null,
        params string[] extraArgs)
    {
        var args = new[]
            {
                "--urls", "http://127.0.0.1:0",
                "--environment", "Production",
            }
            .Concat(extraArgs)
            .ToArray();
        var app = ApiApplication.Build(args, configureServices);
        await app.StartAsync();
        var address = app.Urls.Single();
        var client = new HttpClient { BaseAddress = new Uri(address) };
        return new DemoApiTestServer(app, client);
    }

    public async Task<(HttpStatusCode Status, JsonDocument Body, string Raw)> GetJsonAsync(string path)
    {
        using var response = await Client.GetAsync(path);
        var raw = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, JsonDocument.Parse(raw), raw);
    }

    public async Task<(HttpStatusCode Status, JsonDocument Body, string Raw)> SendAsync(
        HttpMethod method,
        string path,
        string? body = null,
        string contentType = "application/json")
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, contentType);
        }

        using var response = await Client.SendAsync(request);
        var raw = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, JsonDocument.Parse(raw), raw);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.StopAsync();
        await App.DisposeAsync();
    }
}

public sealed class DefaultDemoApiFixture : IAsyncLifetime
{
    internal DemoApiTestServer Server { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Server = await DemoApiTestServer.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await Server.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class DefaultDemoApiCollection : ICollectionFixture<DefaultDemoApiFixture>
{
    public const string Name = "DefaultDemoApi";
}
