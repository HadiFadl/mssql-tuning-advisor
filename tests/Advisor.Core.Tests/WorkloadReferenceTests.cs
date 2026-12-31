using System.Text.Json;
using System.Text.Json.Nodes;
using Advisor.Core.Workload;
using Xunit;

namespace Advisor.Core.Tests;

public sealed class WorkloadReferenceTests
{
    [Fact]
    public void Raw_fixture_produces_expected_grains_categories_and_waits()
    {
        var batch = TestFixtures.RawOrders();
        var rollup = WorkloadAggregator.Aggregate(batch);

        Assert.Equal("demo-1", rollup.DbEpoch);
        Assert.Equal(WorkloadInputFormat.RawMicroseconds, rollup.InputFormat);
        Assert.Equal(6, rollup.Runtime.Count);
        Assert.Equal(4, rollup.Waits.Count);

        var q42Interval1 = new RuntimeGrainKey("demo-1", 420, 1, 0);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(600, 12000, 90000, 600000),
            rollup.Runtime[q42Interval1]);

        var q42Interval2 = new RuntimeGrainKey("demo-1", 420, 2, 0);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(600, 24000, 150000, 1200000),
            rollup.Runtime[q42Interval2]);

        var q77Interval1 = new RuntimeGrainKey("demo-1", 770, 1, 0);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(1500, 72000, 480000, 5100000),
            rollup.Runtime[q77Interval1]);

        var aborted = new RuntimeGrainKey("demo-1", 420, 2, 3);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(5, 10, 3000, 500),
            rollup.Runtime[aborted]);

        var failed = new RuntimeGrainKey("demo-1", 420, 2, 4);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(1, 1.2, 3, 20),
            rollup.Runtime[failed]);

        Assert.Equal(2, rollup.QueryByPlan.Count);
        Assert.Equal(42, rollup.QueryByPlan[new PlanIdentityKey("demo-1", 420)]);
        Assert.Equal(77, rollup.QueryByPlan[new PlanIdentityKey("demo-1", 770)]);

        Assert.Equal(
            2000,
            rollup.Waits[new WaitGrainKey("demo-1", 420, 1, 0, "Buffer IO")]);
        Assert.Equal(
            150,
            rollup.Waits[new WaitGrainKey("demo-1", 420, 1, 0, "Lock")]);
        Assert.Equal(
            1600,
            rollup.Waits[new WaitGrainKey("demo-1", 420, 2, 0, "Buffer IO")]);
        Assert.Equal(
            5000,
            rollup.Waits[new WaitGrainKey("demo-1", 420, 2, 3, "Lock")]);
    }

    [Fact]
    public void Analysis_matches_reference_for_Q42_Q77_and_all_regular_work()
    {
        var rollup = WorkloadAggregator.Aggregate(TestFixtures.RawOrders());
        var analysis = WorkloadAnalysis.Create(rollup);

        TestFixtures.AssertMetrics(
            new WorkloadMetrics(4200, 180000, 1200000, 12000000),
            analysis.AllRegular);

        var q42 = analysis.FindQuery(42);
        Assert.NotNull(q42);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(1200, 36000, 240000, 1800000),
            q42.Regular);
        Assert.Equal(200, q42.MeanDurationMs);
        Assert.Equal(18.5, q42.ExposurePoints);
        Assert.Equal([420], q42.PlanIds);
        Assert.Equal([1, 2], q42.RegularIntervalIds);
        Assert.Equal(2, q42.WaitMilliseconds!.Count);
        Assert.Equal(3600, q42.WaitMilliseconds["Buffer IO"]);
        Assert.Equal(150, q42.WaitMilliseconds["Lock"]);

        TestFixtures.AssertMetrics(
            new WorkloadMetrics(5, 10, 3000, 500),
            q42.ExecutionTypes[3]);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(1, 1.2, 3, 20),
            q42.ExecutionTypes[4]);

        Assert.Equal([1, 2], q42.Intervals.Select(interval => interval.IntervalId).ToArray());
        var interval1 = q42.Intervals[0];
        var interval1Regular = Assert.Single(interval1.Executions);
        Assert.Equal(0, interval1Regular.ExecutionType);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(600, 12000, 90000, 600000),
            interval1Regular.Metrics);
        Assert.Equal(2000, interval1Regular.WaitMilliseconds!["Buffer IO"]);
        Assert.Equal(150, interval1Regular.WaitMilliseconds!["Lock"]);
        var interval2 = q42.Intervals[1];
        Assert.Equal([0, 3, 4], interval2.Executions.Select(execution => execution.ExecutionType).ToArray());
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(600, 24000, 150000, 1200000),
            interval2.Executions[0].Metrics);
        Assert.Equal(1600, interval2.Executions[0].WaitMilliseconds!["Buffer IO"]);
        Assert.False(interval2.Executions[0].WaitMilliseconds!.ContainsKey("Lock"));
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(5, 10, 3000, 500),
            interval2.Executions[1].Metrics);
        Assert.Equal(5000, interval2.Executions[1].WaitMilliseconds!["Lock"]);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(1, 1.2, 3, 20),
            interval2.Executions[2].Metrics);
        Assert.Null(interval2.Executions[2].WaitMilliseconds);

        var q77 = analysis.FindQuery(77);
        Assert.NotNull(q77);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(3000, 144000, 960000, 10200000),
            q77.Regular);
        Assert.Equal(320, q77.MeanDurationMs);
        Assert.Equal(81.5, q77.ExposurePoints);
        Assert.Null(q77.WaitMilliseconds);

        Assert.Equal([77, 42], analysis.Queries.Select(query => query.QueryId).ToArray());

        using var expected = TestFixtures.Expected();
        var expectedRoot = expected.RootElement;
        Assert.Equal(expectedRoot.GetProperty("db_epoch").GetString(), analysis.DbEpoch);

        var expectedRegular = expectedRoot.GetProperty("regular");
        Assert.Equal(expectedRegular.GetProperty("calls").GetInt64(), q42.Regular.Calls);
        TestFixtures.AssertNear(
            expectedRegular.GetProperty("cpu_ms").GetDouble(),
            q42.Regular.CpuMs);
        TestFixtures.AssertNear(
            expectedRegular.GetProperty("duration_ms").GetDouble(),
            q42.Regular.DurationMs);
        TestFixtures.AssertNear(
            expectedRegular.GetProperty("read_pages").GetDouble(),
            q42.Regular.ReadPages);

        var expectedAll = expectedRoot.GetProperty("all_regular");
        Assert.Equal(expectedAll.GetProperty("calls").GetInt64(), analysis.AllRegular.Calls);
        TestFixtures.AssertNear(
            expectedAll.GetProperty("cpu_ms").GetDouble(),
            analysis.AllRegular.CpuMs);
        TestFixtures.AssertNear(
            expectedAll.GetProperty("duration_ms").GetDouble(),
            analysis.AllRegular.DurationMs);
        TestFixtures.AssertNear(
            expectedAll.GetProperty("read_pages").GetDouble(),
            analysis.AllRegular.ReadPages);

        TestFixtures.AssertNear(
            expectedRoot.GetProperty("mean_duration_ms").GetDouble(),
            q42.MeanDurationMs!.Value);
        TestFixtures.AssertNear(
            expectedRoot.GetProperty("priority_points").GetDouble(),
            q42.ExposurePoints!.Value);
        Assert.Equal(JsonValueKind.Null, expectedRoot.GetProperty("measured_savings").ValueKind);

        var expectedWaits = expectedRoot.GetProperty("wait_ms");
        Assert.Equal(expectedWaits.EnumerateObject().Count(), q42.WaitMilliseconds.Count);
        foreach (var wait in expectedWaits.EnumerateObject())
        {
            Assert.Equal(wait.Value.GetDouble(), q42.WaitMilliseconds[wait.Name]);
        }
    }

    [Fact]
    public void Both_input_formats_produce_identical_rollups_and_analyses()
    {
        var rawRollup = WorkloadAggregator.Aggregate(TestFixtures.RawOrders());
        var aggregatedRollup = WorkloadAggregator.Aggregate(TestFixtures.AggregatedIntervalTotals());

        Assert.Equal(WorkloadInputFormat.AggregatedMilliseconds, aggregatedRollup.InputFormat);
        Assert.Equal(rawRollup.DbEpoch, aggregatedRollup.DbEpoch);
        Assert.Equal(rawRollup.Window, aggregatedRollup.Window);
        Assert.Equal(rawRollup.Runtime.Count, aggregatedRollup.Runtime.Count);
        Assert.Equal(rawRollup.Waits.Count, aggregatedRollup.Waits.Count);
        Assert.Equal(rawRollup.QueryByPlan, aggregatedRollup.QueryByPlan);

        foreach (var entry in rawRollup.Runtime)
        {
            Assert.True(aggregatedRollup.Runtime.ContainsKey(entry.Key), $"Missing {entry.Key}");
            TestFixtures.AssertMetrics(entry.Value, aggregatedRollup.Runtime[entry.Key]);
        }

        foreach (var entry in rawRollup.Waits)
        {
            Assert.True(aggregatedRollup.Waits.ContainsKey(entry.Key), $"Missing {entry.Key}");
            TestFixtures.AssertNear(entry.Value, aggregatedRollup.Waits[entry.Key]);
        }

        var rawAnalysis = WorkloadAnalysis.Create(rawRollup);
        var aggregatedAnalysis = WorkloadAnalysis.Create(aggregatedRollup);
        TestFixtures.AssertMetrics(rawAnalysis.AllRegular, aggregatedAnalysis.AllRegular);
        Assert.Equal(
            rawAnalysis.Queries.Select(query => query.QueryId),
            aggregatedAnalysis.Queries.Select(query => query.QueryId));

        foreach (var rawQuery in rawAnalysis.Queries)
        {
            var aggregatedQuery = aggregatedAnalysis.FindQuery(rawQuery.QueryId);
            Assert.NotNull(aggregatedQuery);
            TestFixtures.AssertMetrics(rawQuery.Regular, aggregatedQuery.Regular);
            Assert.Equal(rawQuery.MeanDurationMs, aggregatedQuery.MeanDurationMs);
            Assert.Equal(rawQuery.ExposurePoints, aggregatedQuery.ExposurePoints);
            Assert.Equal(rawQuery.PlanIds, aggregatedQuery.PlanIds);
            Assert.Equal(rawQuery.RegularIntervalIds, aggregatedQuery.RegularIntervalIds);
            Assert.Equal(
                rawQuery.ExecutionTypes.Keys.Order(),
                aggregatedQuery.ExecutionTypes.Keys.Order());

            foreach (var category in rawQuery.ExecutionTypes)
            {
                TestFixtures.AssertMetrics(
                    category.Value,
                    aggregatedQuery.ExecutionTypes[category.Key]);
            }

            if (rawQuery.WaitMilliseconds is null)
            {
                Assert.Null(aggregatedQuery.WaitMilliseconds);
            }
            else
            {
                Assert.NotNull(aggregatedQuery.WaitMilliseconds);
                Assert.Equal(
                    rawQuery.WaitMilliseconds.OrderBy(entry => entry.Key),
                    aggregatedQuery.WaitMilliseconds.OrderBy(entry => entry.Key));
            }
        }
    }

    [Fact]
    public void Changing_one_aggregated_total_breaks_parity_with_raw_fixture()
    {
        var node = TestFixtures.AggregatedNode();
        var first = node["runtime"]!.AsArray()[0]!.AsObject();
        first["duration_ms"] = first["duration_ms"]!.GetValue<double>() + 1;

        var mutated = WorkloadJsonReader.Read(TestFixtures.Serialize(node));
        var rawRollup = WorkloadAggregator.Aggregate(TestFixtures.RawOrders());
        var mutatedRollup = WorkloadAggregator.Aggregate(mutated);

        var key = new RuntimeGrainKey("demo-1", 420, 1, 0);
        Assert.NotEqual(rawRollup.Runtime[key].DurationMs, mutatedRollup.Runtime[key].DurationMs);
    }

    [Fact]
    public void Reader_counts_supplied_fixtures_and_rejects_precomputed_expected_file()
    {
        Assert.IsType<RawWorkloadBatch>(
            WorkloadJsonReader.Read(TestFixtures.ReadText("reference/fixtures/orders.json")));
        Assert.IsType<AggregatedWorkloadBatch>(
            WorkloadJsonReader.Read(TestFixtures.ReadText("fixtures/interval_totals.json")));

        Assert.Throws<WorkloadValidationException>(
            () => WorkloadJsonReader.Read(TestFixtures.ReadText("reference/fixtures/expected.json")));
    }
}
