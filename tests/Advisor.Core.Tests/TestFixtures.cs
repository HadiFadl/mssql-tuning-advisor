using System.Text.Json;
using System.Text.Json.Nodes;
using Advisor.Core.Workload;
using Xunit;

namespace Advisor.Core.Tests;

internal static class TestFixtures
{
    public static string Root { get; } = FindRepositoryRoot();

    public static string ReadText(string relativePath) =>
        File.ReadAllText(Path.Combine(Root, relativePath));

    public static RawWorkloadBatch RawOrders() =>
        WorkloadJsonReader.ReadRaw(ReadText("reference/fixtures/orders.json"));

    public static AggregatedWorkloadBatch AggregatedIntervalTotals() =>
        WorkloadJsonReader.ReadAggregated(ReadText("fixtures/interval_totals.json"));

    public static JsonDocument Expected() =>
        JsonDocument.Parse(ReadText("reference/fixtures/expected.json"));

    public static JsonNode RawOrdersNode() =>
        JsonNode.Parse(ReadText("reference/fixtures/orders.json"))
        ?? throw new InvalidOperationException("Could not parse raw fixture.");

    public static JsonNode AggregatedNode() =>
        JsonNode.Parse(ReadText("fixtures/interval_totals.json"))
        ?? throw new InvalidOperationException("Could not parse aggregated fixture.");

    public static string Serialize(JsonNode node) => node.ToJsonString();

    public static void AssertNear(double expected, double actual)
    {
        Assert.Equal(expected, actual, 9);
    }

    public static void AssertMetrics(
        WorkloadMetrics expected,
        WorkloadMetrics actual)
    {
        Assert.Equal(expected.Calls, actual.Calls);
        AssertNear(expected.CpuMs, actual.CpuMs);
        AssertNear(expected.DurationMs, actual.DurationMs);
        AssertNear(expected.ReadPages, actual.ReadPages);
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
