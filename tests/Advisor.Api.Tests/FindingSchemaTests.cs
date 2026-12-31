using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using Xunit;

namespace Advisor.Api.Tests;

[Collection(DefaultDemoApiCollection.Name)]
public sealed class FindingSchemaTests
{
    private readonly DefaultDemoApiFixture _fixture;

    public FindingSchemaTests(DefaultDemoApiFixture fixture)
    {
        _fixture = fixture;
    }

    private DemoApiTestServer Server => _fixture.Server;

    [Fact]
    public async Task Finding_responses_validate_against_JSON_Schema_2020_12()
    {
        var schema = JsonSchema.FromText(ApiTestData.FindingSchema());
        var options = new EvaluationOptions { OutputFormat = OutputFormat.List };

        foreach (var path in new[] { "/v1/findings/demo-1-q42-1", "/v1/findings/demo-1-q77-1" })
        {
            var (status, document, raw) = await Server.GetJsonAsync(path);
            using (document)
            {
                Assert.Equal(HttpStatusCode.OK, status);
                using var parsed = JsonDocument.Parse(raw);
                var result = schema.Evaluate(parsed.RootElement, options);
                Assert.True(result.IsValid, $"Finding schema validation failed for {path}.");
            }
        }
    }

    [Fact]
    public async Task Finding_schema_validation_rejects_negative_mutations()
    {
        var schema = JsonSchema.FromText(ApiTestData.FindingSchema());
        var options = new EvaluationOptions { OutputFormat = OutputFormat.List };

        var (status, document, raw) = await Server.GetJsonAsync("/v1/findings/demo-1-q42-1");
        using (document)
        {
            Assert.Equal(HttpStatusCode.OK, status);
            var valid = JsonNode.Parse(raw) ??
                throw new InvalidOperationException("Finding response could not be parsed.");
            using (var validDocument = JsonDocument.Parse(raw))
            {
                Assert.True(schema.Evaluate(validDocument.RootElement, options).IsValid);
            }

            var mutations = new (string Name, Action<JsonNode> Mutate)[]
            {
                ("missing required can_execute", node => node.AsObject().Remove("can_execute")),
                ("executable finding", node => node["can_execute"] = true),
                ("extra property", node => node["sql"] = "SELECT 1"),
                ("exposure above maximum", node => node["exposure_points"] = 101),
                ("unknown grade", node => node["grade"] = "high"),
                ("empty evidence", node => node["evidence"] = new JsonArray()),
                ("unknown review status", node => node["review_status"] = "ready"),
                ("schema version changed", node => node["schema_version"] = 2),
                ("missing required reason", node => node.AsObject().Remove("reason_to_abstain")),
                ("empty plan ids", node => node["plan_ids"] = new JsonArray()),
                ("empty validation", node => node["validation"] = new JsonArray()),
            };

            foreach (var (name, mutate) in mutations)
            {
                var copy = valid.DeepClone();
                mutate(copy);
                using var mutated = JsonDocument.Parse(copy.ToJsonString());
                var result = schema.Evaluate(mutated.RootElement, options);
                Assert.False(result.IsValid, $"Schema accepted negative mutation: {name}.");
            }
        }
    }
}
