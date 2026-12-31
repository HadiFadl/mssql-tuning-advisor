using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Advisor.Api;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Advisor.Api.Tests;

[Collection(DefaultDemoApiCollection.Name)]
public sealed class ApiErrorAndSecurityTests
{
    private readonly DefaultDemoApiFixture _fixture;

    public ApiErrorAndSecurityTests(DefaultDemoApiFixture fixture)
    {
        _fixture = fixture;
    }

    private DemoApiTestServer Server => _fixture.Server;

    [Fact]
    public async Task OpenApi_description_is_versioned_and_has_only_read_only_routes()
    {
        var (status, document, raw) = await Server.GetJsonAsync("/openapi/v1.json");
        using (document)
        {
            Assert.Equal(HttpStatusCode.OK, status);
            var root = document.RootElement;
            Assert.Equal("3.1.0", root.GetProperty("openapi").GetString());
            Assert.Equal("v1", root.GetProperty("info").GetProperty("version").GetString());

            var expectedPaths = new[]
            {
                "/health",
                "/openapi/v1.json",
                "/v1/analyses/demo",
                "/v1/analyses/demo/queries",
                "/v1/analyses/demo/queries/{id}",
                "/v1/queries/{id}/history",
                "/v1/analyses/demo/findings",
                "/v1/findings/{id}",
                "/v1/findings/{id}/evidence",
                "/v1/findings/{id}/recommendation",
            };
            var paths = root.GetProperty("paths");
            var actualPaths = paths.EnumerateObject().Select(property => property.Name).ToArray();
            Assert.Equal(expectedPaths.Order(), actualPaths.Order());
            foreach (var path in paths.EnumerateObject())
            {
                var operations = path.Value.EnumerateObject().Select(operation => operation.Name).ToArray();
                Assert.Equal(["get"], operations);
            }

            Assert.DoesNotContain(
                actualPaths,
                path => path.Contains("execute", StringComparison.OrdinalIgnoreCase)
                    || path.Contains("targets", StringComparison.OrdinalIgnoreCase)
                    || path.Contains("experiments", StringComparison.OrdinalIgnoreCase));
            var parsedFile = JsonNode.Parse(ApiTestData.OpenApiDocument());
            var parsedServed = JsonNode.Parse(raw);
            Assert.True(JsonNode.DeepEquals(parsedFile, parsedServed));
        }
    }

    [Fact]
    public async Task Unknown_query_and_finding_ids_return_structured_404()
    {
        var paths = new[]
        {
            ("/v1/analyses/demo/queries/999", "query_not_found"),
            ("/v1/queries/999/history", "query_not_found"),
            ("/v1/findings/not-a-finding", "finding_not_found"),
            ("/v1/findings/not-a-finding/evidence", "finding_not_found"),
            ("/v1/findings/not-a-finding/recommendation", "finding_not_found"),
        };

        foreach (var (path, expectedCode) in paths)
        {
            var (status, document, raw) = await Server.GetJsonAsync(path);
            using (document)
            {
                Assert.Equal(HttpStatusCode.NotFound, status);
                var error = document.RootElement.GetProperty("error");
                Assert.Equal(expectedCode, error.GetProperty("code").GetString());
                Assert.Equal(404, error.GetProperty("status").GetInt32());
                Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
                Assert.DoesNotContain("orders.json", raw, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("interval_totals", raw, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(ApiTestData.Root, raw, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public async Task Invalid_identifiers_return_structured_400()
    {
        var queryPaths = new[]
        {
            "/v1/queries/abc/history",
            "/v1/queries/0/history",
            "/v1/queries/-1/history",
            "/v1/queries/999999999999999999999999999999/history",
            "/v1/analyses/demo/queries/not-a-number",
        };

        foreach (var path in queryPaths)
        {
            var (status, document, _) = await Server.GetJsonAsync(path);
            using (document)
            {
                Assert.Equal(HttpStatusCode.BadRequest, status);
                var error = document.RootElement.GetProperty("error");
                Assert.Equal("invalid_query_id", error.GetProperty("code").GetString());
                Assert.Equal(400, error.GetProperty("status").GetInt32());
            }
        }

        var longFindingId = new string('a', 300);
        var (findingStatus, findingDocument, _) = await Server.GetJsonAsync($"/v1/findings/{longFindingId}");
        using (findingDocument)
        {
            Assert.Equal(HttpStatusCode.BadRequest, findingStatus);
            Assert.Equal(
                "invalid_finding_id",
                findingDocument.RootElement.GetProperty("error").GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Query_parameters_paths_urls_and_sql_are_rejected_without_execution()
    {
        var rejectedPaths = new[]
        {
            "/v1/analyses/demo?path=..%2F..%2Freference%2Ffixtures%2Forders.json",
            "/v1/queries/42/history?url=http%3A%2F%2Fexample.invalid%2Ftarget",
            "/v1/findings/demo-1-q42-1?sql=DROP%20TABLE%20dbo.Orders",
            "/v1/analyses/demo?input_kind=aggregated_milliseconds",
        };

        foreach (var path in rejectedPaths)
        {
            var (status, document, raw) = await Server.GetJsonAsync(path);
            using (document)
            {
                Assert.Equal(HttpStatusCode.BadRequest, status);
                var error = document.RootElement.GetProperty("error");
                Assert.Equal("invalid_request", error.GetProperty("code").GetString());
                Assert.Equal(400, error.GetProperty("status").GetInt32());
                Assert.DoesNotContain("dbo.Orders", raw, StringComparison.Ordinal);
                Assert.DoesNotContain("\"runtime\"", raw, StringComparison.Ordinal);
            }
        }

        var (postStatus, postDocument, _) = await Server.SendAsync(
            HttpMethod.Post,
            "/v1/analyses/demo",
            """{"sql":"SELECT * FROM dbo.Orders"}""");
        using (postDocument)
        {
            Assert.Equal(HttpStatusCode.MethodNotAllowed, postStatus);
            Assert.Equal(
                "method_not_allowed",
                postDocument.RootElement.GetProperty("error").GetProperty("code").GetString());
        }

        var (executeStatus, executeDocument, _) = await Server.SendAsync(
            HttpMethod.Post,
            "/v1/execute",
            """{"sql":"DROP TABLE dbo.Orders"}""");
        using (executeDocument)
        {
            Assert.Equal(HttpStatusCode.NotFound, executeStatus);
            Assert.Equal(
                "not_found",
                executeDocument.RootElement.GetProperty("error").GetProperty("code").GetString());
        }

        var (unknownStatus, unknownDocument, _) = await Server.GetJsonAsync("/v1/findings/demo-1-q42-1/execute");
        using (unknownDocument)
        {
            Assert.Equal(HttpStatusCode.NotFound, unknownStatus);
            Assert.Equal(
                "not_found",
                unknownDocument.RootElement.GetProperty("error").GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Responses_contain_no_raw_SQL_executable_flags_or_fixture_paths()
    {
        var paths = new[]
        {
            "/v1/analyses/demo",
            "/v1/analyses/demo/queries",
            "/v1/analyses/demo/queries/42",
            "/v1/analyses/demo/queries/77",
            "/v1/queries/42/history",
            "/v1/queries/77/history",
            "/v1/analyses/demo/findings",
            "/v1/findings/demo-1-q42-1",
            "/v1/findings/demo-1-q77-1",
            "/v1/findings/demo-1-q42-1/evidence",
            "/v1/findings/demo-1-q42-1/recommendation",
            "/v1/findings/demo-1-q77-1/evidence",
            "/v1/findings/demo-1-q77-1/recommendation",
        };
        var sqlPattern = new Regex(
            @"\b(SELECT|INSERT|UPDATE|DELETE|DROP|ALTER|MERGE|TRUNCATE|CREATE\s+INDEX)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        foreach (var path in paths)
        {
            using var response = await Server.Client.GetAsync(path);
            var raw = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain("orders.json", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("interval_totals", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("diagnostic_case_q42", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(ApiTestData.Root, raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("connection string", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("password", raw, StringComparison.OrdinalIgnoreCase);
            Assert.False(sqlPattern.IsMatch(raw), $"Response for {path} appears to contain raw SQL.");
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            Assert.True(response.Headers.TryGetValues("X-Content-Type-Options", out var values));
            Assert.Contains("nosniff", values);

            using var document = JsonDocument.Parse(raw);
            AssertJsonBoundaries(document.RootElement, path);
        }
    }

    [Fact]
    public async Task Disabled_demo_returns_404_for_data_endpoints_and_keeps_health_available()
    {
        var source = new StaticDemoFixtureSource(ApiTestData.RawWorkload(), ApiTestData.DiagnosticCaseQ42());
        await using var server = await DemoApiTestServer.StartAsync(
            services => services.AddSingleton<IDemoFixtureSource>(source),
            "--Advisor:Demo:Enabled=false");

        var (healthStatus, healthDocument, healthRaw) = await server.GetJsonAsync("/health");
        using (healthDocument)
        {
            Assert.Equal(HttpStatusCode.OK, healthStatus);
            Assert.Equal("ok", healthDocument.RootElement.GetProperty("status").GetString());
            Assert.Equal("Advisor.Api", healthDocument.RootElement.GetProperty("service").GetString());
            Assert.DoesNotContain("connection", healthRaw, StringComparison.OrdinalIgnoreCase);
        }

        var dataPaths = new[]
        {
            "/v1/analyses/demo",
            "/v1/analyses/demo/queries",
            "/v1/queries/42/history",
            "/v1/analyses/demo/findings",
            "/v1/findings/demo-1-q42-1",
            "/v1/findings/demo-1-q42-1/evidence",
            "/v1/findings/demo-1-q42-1/recommendation",
            "/v1/analyses/demo?path=orders.json",
        };
        foreach (var path in dataPaths)
        {
            var (status, document, raw) = await server.GetJsonAsync(path);
            using (document)
            {
                Assert.Equal(HttpStatusCode.NotFound, status);
                var error = document.RootElement.GetProperty("error");
                Assert.Equal("demo_disabled", error.GetProperty("code").GetString());
                Assert.Equal(404, error.GetProperty("status").GetInt32());
                Assert.DoesNotContain("orders.json", raw, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("fixtures", raw, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("reference", raw, StringComparison.OrdinalIgnoreCase);
            }
        }

        Assert.Equal(0, source.LoadCount);
    }

    [Fact]
    public async Task Malformed_injected_fixture_returns_structured_500_without_disclosure()
    {
        var source = new StaticDemoFixtureSource("""{"synthetic":false}""");
        await using var server = await DemoApiTestServer.StartAsync(
            services => services.AddSingleton<IDemoFixtureSource>(source));

        var (status, document, raw) = await server.GetJsonAsync("/v1/analyses/demo");
        using (document)
        {
            Assert.Equal(HttpStatusCode.InternalServerError, status);
            var error = document.RootElement.GetProperty("error");
            Assert.Equal("internal_error", error.GetProperty("code").GetString());
            Assert.Equal(500, error.GetProperty("status").GetInt32());
            Assert.DoesNotContain("synthetic workload", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(ApiTestData.Root, raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("   at ", raw, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Internal_error_response_keeps_no_store_and_nosniff_headers()
    {
        var source = new StaticDemoFixtureSource("""{"synthetic":false}""");
        await using var server = await DemoApiTestServer.StartAsync(
            services => services.AddSingleton<IDemoFixtureSource>(source));

        using var response = await server.Client.GetAsync("/v1/analyses/demo");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.True(response.Headers.TryGetValues("X-Content-Type-Options", out var values));
        Assert.Contains("nosniff", values);
    }

    [Fact]
    public void Non_loopback_binding_is_rejected()
    {
        foreach (var url in new[] { "http://0.0.0.0:5080", "http://*:5080", "http://192.168.1.10:5080" })
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                ApiApplication.Build(["--urls", url, "--environment", "Production"]));
            Assert.Contains("loopback", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Non_loopback_kestrel_endpoint_binding_is_rejected()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            ApiApplication.Build(
            [
                "--Kestrel:Endpoints:Http:Url",
                "http://0.0.0.0:5080",
                "--environment",
                "Production",
            ]));
        Assert.Contains("loopback", exception.Message, StringComparison.OrdinalIgnoreCase);

        var wildcardPortsException = Assert.Throws<InvalidOperationException>(() =>
            ApiApplication.Build(["--HTTP_PORTS", "5080", "--environment", "Production"]));
        Assert.Contains("loopback", wildcardPortsException.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertJsonBoundaries(JsonElement element, string path)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    Assert.DoesNotContain(
                        property.Name,
                        new[] { "sql", "raw_sql", "query_text", "statement_sql", "execute_url" });
                    if (property.Name == "can_execute")
                    {
                        Assert.True(
                            property.Value.ValueKind == JsonValueKind.False,
                            $"can_execute must be false in {path}.");
                    }

                    AssertJsonBoundaries(property.Value, path);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    AssertJsonBoundaries(item, path);
                }

                break;
        }
    }
}
