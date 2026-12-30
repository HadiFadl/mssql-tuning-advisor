using System.Text.Json.Nodes;
using Advisor.Core.Workload;
using Xunit;

namespace Advisor.Core.Tests;

public sealed class WorkloadJsonValidationTests
{
    public static TheoryData<string> RawMutations =>
        new()
        {
            "synthetic_false",
            "missing_epoch",
            "missing_window",
            "empty_window",
            "non_utc_window",
            "reversed_window",
            "missing_runtime",
            "missing_waits",
            "runtime_not_array",
            "null_average",
            "non_finite_marker",
            "negative_average",
            "zero_count",
            "missing_category",
            "negative_wait",
            "conflicting_plan",
            "aggregated_marker",
            "unknown_marker",
        };

    public static TheoryData<string> AggregatedMutations =>
        new()
        {
            "synthetic_false",
            "missing_epoch",
            "missing_window",
            "non_boolean_complete",
            "missing_runtime",
            "missing_waits",
            "calls_not_integer",
            "null_cpu",
            "negative_cpu",
            "negative_duration",
            "missing_category_name",
            "negative_wait",
            "conflicting_wait_id",
            "wrong_input_kind",
        };

    [Theory]
    [MemberData(nameof(RawMutations))]
    public void Raw_fixture_mutations_fail_validation(string mutation)
    {
        var node = TestFixtures.RawOrdersNode();
        MutateRaw(node, mutation);
        var exception = Assert.Throws<WorkloadValidationException>(
            () => WorkloadJsonReader.ReadAndAggregate(TestFixtures.Serialize(node)));
        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
    }

    [Theory]
    [MemberData(nameof(AggregatedMutations))]
    public void Aggregated_fixture_mutations_fail_validation(string mutation)
    {
        var node = TestFixtures.AggregatedNode();
        MutateAggregated(node, mutation);
        var exception = Assert.Throws<WorkloadValidationException>(
            () => WorkloadJsonReader.ReadAndAggregate(TestFixtures.Serialize(node)));
        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
    }

    [Fact]
    public void Invalid_and_cross_format_reader_calls_are_rejected()
    {
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadJsonReader.Read("{"));
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadJsonReader.Read("[]"));
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadJsonReader.ReadRaw(TestFixtures.ReadText("fixtures/interval_totals.json")));

        var aggregatedWithoutMarker = TestFixtures.AggregatedNode();
        aggregatedWithoutMarker.AsObject().Remove("input_kind");
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadJsonReader.Read(TestFixtures.Serialize(aggregatedWithoutMarker)));
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadJsonReader.ReadAggregated(TestFixtures.ReadText("reference/fixtures/orders.json")));
    }

    [Fact]
    public void Json_reader_accepts_raw_marker_and_aggregated_explicit_reader()
    {
        var rawNode = TestFixtures.RawOrdersNode();
        rawNode["input_kind"] = "raw_microseconds";
        var raw = WorkloadJsonReader.Read(TestFixtures.Serialize(rawNode));
        Assert.IsType<RawWorkloadBatch>(raw);
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadJsonReader.ReadRaw(TestFixtures.ReadText("fixtures/interval_totals.json")));

        var aggregatedWithoutMarker = TestFixtures.AggregatedNode();
        aggregatedWithoutMarker.AsObject().Remove("input_kind");
        var aggregated = WorkloadJsonReader.ReadAggregated(TestFixtures.Serialize(aggregatedWithoutMarker));
        Assert.IsType<AggregatedWorkloadBatch>(aggregated);
        Assert.Equal(6, WorkloadAggregator.Aggregate(aggregated).Runtime.Count);
    }

    [Fact]
    public void Empty_wait_capture_and_incomplete_window_are_valid_inputs()
    {
        var rawNode = TestFixtures.RawOrdersNode();
        rawNode["waits"] = new JsonArray();
        rawNode["window"]!["complete"] = false;
        var rollup = WorkloadJsonReader.ReadAndAggregate(TestFixtures.Serialize(rawNode));

        Assert.Empty(rollup.Waits);
        Assert.False(rollup.Window.Complete);
        var analysis = WorkloadAnalysis.Create(rollup);
        Assert.Null(analysis.FindQuery(42)!.WaitMilliseconds);
        Assert.Null(analysis.FindQuery(42)!.ExposurePoints);
    }

    private static void MutateRaw(JsonNode root, string mutation)
    {
        var runtime = root["runtime"]!.AsArray();
        var waits = root["waits"]!.AsArray();
        switch (mutation)
        {
            case "synthetic_false":
                root["synthetic"] = false;
                break;
            case "missing_epoch":
                root.AsObject().Remove("db_epoch");
                break;
            case "missing_window":
                root.AsObject().Remove("window");
                break;
            case "empty_window":
                root["window"] = new JsonObject();
                break;
            case "non_utc_window":
                root["window"]!["start_utc"] = "2026-01-05T10:00:00+02:00";
                break;
            case "reversed_window":
                root["window"]!["end_utc"] = "2026-01-05T08:00:00Z";
                break;
            case "missing_runtime":
                root.AsObject().Remove("runtime");
                break;
            case "missing_waits":
                root.AsObject().Remove("waits");
                break;
            case "runtime_not_array":
                root["runtime"] = new JsonObject();
                break;
            case "null_average":
                runtime[0]!["avg_duration"] = null;
                break;
            case "non_finite_marker":
                runtime[0]!["avg_cpu_time"] = "NaN";
                break;
            case "negative_average":
                runtime[0]!["avg_logical_io_reads"] = -1;
                break;
            case "zero_count":
                runtime[0]!["count_executions"] = 0;
                break;
            case "missing_category":
                waits[0]!.AsObject().Remove("category");
                break;
            case "negative_wait":
                waits[0]!["total_query_wait_time_ms"] = -1;
                break;
            case "conflicting_plan":
                runtime[3]!["query_id"] = 88;
                break;
            case "aggregated_marker":
                root["input_kind"] = "aggregated_milliseconds";
                break;
            case "unknown_marker":
                root["input_kind"] = "raw_unknown";
                break;
            default:
                throw new InvalidOperationException($"Unknown mutation {mutation}");
        }
    }

    private static void MutateAggregated(JsonNode root, string mutation)
    {
        var runtime = root["runtime"]!.AsArray();
        var waits = root["waits"]!.AsArray();
        switch (mutation)
        {
            case "synthetic_false":
                root["synthetic"] = false;
                break;
            case "missing_epoch":
                root.AsObject().Remove("db_epoch");
                break;
            case "missing_window":
                root.AsObject().Remove("window");
                break;
            case "non_boolean_complete":
                root["window"]!["complete"] = "not-a-boolean";
                break;
            case "missing_runtime":
                root.AsObject().Remove("runtime");
                break;
            case "missing_waits":
                root.AsObject().Remove("waits");
                break;
            case "calls_not_integer":
                runtime[0]!["calls"] = 600.5;
                break;
            case "null_cpu":
                runtime[0]!["cpu_ms"] = null;
                break;
            case "negative_cpu":
                runtime[0]!["cpu_ms"] = -1;
                break;
            case "negative_duration":
                runtime[0]!["duration_ms"] = -1;
                break;
            case "missing_category_name":
                waits[0]!.AsObject().Remove("category_name");
                break;
            case "negative_wait":
                waits[0]!["wait_ms"] = -1;
                break;
            case "conflicting_wait_id":
                waits[2]!["wait_category"] = 7;
                break;
            case "wrong_input_kind":
                root["input_kind"] = "raw_milliseconds";
                break;
            default:
                throw new InvalidOperationException($"Unknown mutation {mutation}");
        }
    }
}
