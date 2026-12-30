using Advisor.Core.Workload;
using Xunit;

namespace Advisor.Core.Tests;

public sealed class WorkloadAggregationTests
{
    private static readonly WorkloadWindow CompleteWindow = new(
        new DateTimeOffset(2026, 1, 5, 8, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.Zero),
        true);

    [Fact]
    public void Duplicate_wait_categories_sum_without_multiplying_runtime()
    {
        var batch = new RawWorkloadBatch(
            true,
            "epoch-1",
            CompleteWindow,
            [
                new RawRuntimeRow(1, 42, 420, 0, 10, 2000, 4000, 70),
            ],
            [
                new RawWaitRow(1, 420, 0, "Buffer IO", 100),
                new RawWaitRow(1, 420, 0, "Buffer IO", 200),
                new RawWaitRow(1, 420, 0, "Buffer IO", 300),
                new RawWaitRow(1, 420, 0, "Lock", 50),
            ]);

        var rollup = WorkloadAggregator.Aggregate(batch);
        var key = new RuntimeGrainKey("epoch-1", 420, 1, 0);

        TestFixtures.AssertMetrics(
            new WorkloadMetrics(10, 20, 40, 700),
            rollup.Runtime[key]);
        Assert.Equal(600, rollup.Waits[new WaitGrainKey("epoch-1", 420, 1, 0, "Buffer IO")]);
        Assert.Equal(50, rollup.Waits[new WaitGrainKey("epoch-1", 420, 1, 0, "Lock")]);

        var analysis = WorkloadAnalysis.Create(rollup);
        var query = analysis.FindQuery(42)!;
        TestFixtures.AssertMetrics(new WorkloadMetrics(10, 20, 40, 700), query.Regular);
        Assert.Equal(600, query.WaitMilliseconds!["Buffer IO"]);
        Assert.Equal(50, query.WaitMilliseconds["Lock"]);
    }

    [Fact]
    public void Split_rows_are_weighted_by_executions_not_averaged_directly()
    {
        var batch = new RawWorkloadBatch(
            true,
            "epoch-1",
            CompleteWindow,
            [
                new RawRuntimeRow(1, 42, 420, 0, 100, 10000, 10000, 100),
                new RawRuntimeRow(1, 42, 420, 0, 1, 10000, 1000000, 100),
            ],
            []);

        var analysis = WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(batch));
        var query = analysis.FindQuery(42)!;

        Assert.Equal(101, query.Regular.Calls);
        TestFixtures.AssertNear(1010, query.Regular.CpuMs);
        TestFixtures.AssertNear(2000, query.Regular.DurationMs);
        TestFixtures.AssertNear(2000.0 / 101.0, query.MeanDurationMs!.Value);
    }

    [Fact]
    public void Replay_replaces_complete_grains_and_never_increments()
    {
        var original = WorkloadAggregator.Aggregate(TestFixtures.RawOrders());
        var same = original.ReplaceGrains(original);

        Assert.Equal(original.Runtime.Count, same.Runtime.Count);
        Assert.Equal(1200, WorkloadAnalysis.Create(same).FindQuery(42)!.Regular.Calls);
        Assert.Equal(
            original.Waits[new WaitGrainKey("demo-1", 420, 1, 0, "Buffer IO")],
            same.Waits[new WaitGrainKey("demo-1", 420, 1, 0, "Buffer IO")]);

        var retryNode = TestFixtures.RawOrdersNode();
        retryNode["runtime"]!.AsArray()[0]!["count_executions"] = 301;
        var retry = WorkloadAggregator.Aggregate(
            WorkloadJsonReader.ReadRaw(TestFixtures.Serialize(retryNode)));
        var replaced = original.ReplaceGrains(retry);

        Assert.Equal(
            601,
            replaced.Runtime[new RuntimeGrainKey("demo-1", 420, 1, 0)].Calls);
        Assert.Equal(
            600,
            replaced.Runtime[new RuntimeGrainKey("demo-1", 420, 2, 0)].Calls);
        Assert.Equal(1201, WorkloadAnalysis.Create(replaced).FindQuery(42)!.Regular.Calls);
    }

    [Fact]
    public void Replay_replaces_waits_for_replaced_runtime_grains_only()
    {
        var original = WorkloadAggregator.Aggregate(TestFixtures.RawOrders());
        var retry = new RawWorkloadBatch(
            true,
            "demo-1",
            TestFixtures.RawOrders().Window,
            [
                new RawRuntimeRow(1, 42, 420, 0, 300, 10000, 100000, 800),
                new RawRuntimeRow(1, 42, 420, 0, 300, 30000, 200000, 1200),
            ],
            []);

        var replaced = original.ReplaceGrains(WorkloadAggregator.Aggregate(retry));

        Assert.DoesNotContain(
            replaced.Waits.Keys,
            key => key.IntervalId == 1);
        Assert.Contains(
            replaced.Waits.Keys,
            key => key is { IntervalId: 2, ExecutionType: 0, Category: "Buffer IO" });
        Assert.Contains(
            replaced.Waits.Keys,
            key => key is { IntervalId: 2, ExecutionType: 3, Category: "Lock" });
    }

    [Fact]
    public void Replay_rejects_conflicting_scope_or_format()
    {
        var original = WorkloadAggregator.Aggregate(TestFixtures.RawOrders());

        var differentEpoch = new RawWorkloadBatch(
            true,
            "demo-2",
            original.Window,
            [],
            []);
        Assert.Throws<WorkloadValidationException>(
            () => original.ReplaceGrains(WorkloadAggregator.Aggregate(differentEpoch)));

        var differentWindow = WorkloadAggregator.Aggregate(
            TestFixtures.RawOrders() with
            {
                Window = original.Window with { Complete = false },
            });
        Assert.Throws<WorkloadValidationException>(
            () => original.ReplaceGrains(differentWindow));

        var aggregated = WorkloadAggregator.Aggregate(TestFixtures.AggregatedIntervalTotals());
        Assert.Throws<WorkloadValidationException>(() => original.ReplaceGrains(aggregated));
    }

    [Fact]
    public void Conflicting_plan_identity_within_epoch_is_rejected()
    {
        var batch = new RawWorkloadBatch(
            true,
            "demo-1",
            CompleteWindow,
            [
                new RawRuntimeRow(1, 42, 420, 0, 1, 1000, 1000, 1),
                new RawRuntimeRow(2, 88, 420, 0, 1, 1000, 1000, 1),
            ],
            []);

        var exception = Assert.Throws<WorkloadValidationException>(
            () => WorkloadAggregator.Aggregate(batch));
        Assert.Contains("420", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Incomplete_coverage_suppresses_scores_but_keeps_totals_and_order()
    {
        var original = TestFixtures.RawOrders();
        var raw = original with
        {
            Window = original.Window with { Complete = false },
        };
        var analysis = WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(raw));

        var q42 = analysis.FindQuery(42)!;
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(1200, 36000, 240000, 1800000),
            q42.Regular);
        Assert.Equal(200, q42.MeanDurationMs);
        Assert.Null(q42.ExposurePoints);

        var q77 = analysis.FindQuery(77)!;
        Assert.Null(q77.ExposurePoints);
        Assert.Equal([77, 42], analysis.Queries.Select(query => query.QueryId).ToArray());
    }

    [Fact]
    public void Missing_wait_capture_is_unavailable_and_does_not_change_runtime()
    {
        var raw = TestFixtures.RawOrders() with { Waits = [] };
        var analysis = WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(raw));

        var q42 = analysis.FindQuery(42)!;
        Assert.Null(q42.WaitMilliseconds);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(1200, 36000, 240000, 1800000),
            q42.Regular);
        Assert.Equal(18.5, q42.ExposurePoints);
    }

    [Fact]
    public void Waits_only_for_aborted_executions_do_not_appear_as_regular_target_waits()
    {
        var batch = new RawWorkloadBatch(
            true,
            "epoch-1",
            CompleteWindow,
            [
                new RawRuntimeRow(1, 42, 420, 0, 10, 1000, 2000, 30),
                new RawRuntimeRow(1, 99, 990, 3, 2, 1000, 2000, 30),
            ],
            [
                new RawWaitRow(1, 990, 3, "Lock", 500),
            ]);

        var rollup = WorkloadAggregator.Aggregate(batch);
        Assert.Equal(500, rollup.Waits[new WaitGrainKey("epoch-1", 990, 1, 3, "Lock")]);

        var analysis = WorkloadAnalysis.Create(rollup);
        Assert.Null(analysis.FindQuery(42)!.WaitMilliseconds);
        var abortedOnly = analysis.FindQuery(99)!;
        Assert.Equal(0, abortedOnly.Regular.Calls);
        Assert.Null(abortedOnly.MeanDurationMs);
        Assert.Null(abortedOnly.ExposurePoints);
        Assert.Null(abortedOnly.WaitMilliseconds);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(2, 2, 4, 60),
            abortedOnly.ExecutionTypes[3]);
        Assert.Equal(10, analysis.AllRegular.Calls);
    }

    [Fact]
    public void Zero_denominators_and_no_queries_suppress_scores_without_losing_totals()
    {
        var zeroCpu = new RawWorkloadBatch(
            true,
            "epoch-1",
            CompleteWindow,
            [
                new RawRuntimeRow(1, 42, 420, 0, 10, 0, 2000, 30),
                new RawRuntimeRow(1, 77, 770, 0, 10, 0, 4000, 60),
            ],
            []);
        var analysis = WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(zeroCpu));
        Assert.Null(analysis.FindQuery(42)!.ExposurePoints);
        TestFixtures.AssertMetrics(
            new WorkloadMetrics(20, 0, 60, 900),
            analysis.AllRegular);
        Assert.Equal([77, 42], analysis.Queries.Select(query => query.QueryId).ToArray());

        var empty = new RawWorkloadBatch(true, "epoch-1", CompleteWindow, [], []);
        var emptyAnalysis = WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(empty));
        TestFixtures.AssertMetrics(WorkloadMetrics.Zero, emptyAnalysis.AllRegular);
        Assert.Empty(emptyAnalysis.Queries);
        Assert.Null(new WorkloadMetrics(0, 10, 20, 30).MeanDurationMs);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1)]
    public void Invalid_or_missing_raw_metrics_are_rejected(double invalidValue)
    {
        var batch = new RawWorkloadBatch(
            true,
            "epoch-1",
            CompleteWindow,
            [
                new RawRuntimeRow(1, 42, 420, 0, 10, invalidValue, 2000, 30),
            ],
            []);
        Assert.Throws<WorkloadValidationException>(() => WorkloadAggregator.Aggregate(batch));

        var missing = batch with
        {
            Runtime =
            [
                new RawRuntimeRow(1, 42, 420, 0, 10, null, 2000, 30),
            ],
        };
        Assert.Throws<WorkloadValidationException>(() => WorkloadAggregator.Aggregate(missing));

        var zeroCalls = batch with
        {
            Runtime =
            [
                new RawRuntimeRow(1, 42, 420, 0, 0, 1000, 2000, 30),
            ],
        };
        Assert.Throws<WorkloadValidationException>(() => WorkloadAggregator.Aggregate(zeroCalls));

        var nullCalls = batch with
        {
            Runtime =
            [
                new RawRuntimeRow(1, 42, 420, 0, null, 1000, 2000, 30),
            ],
        };
        Assert.Throws<WorkloadValidationException>(() => WorkloadAggregator.Aggregate(nullCalls));
    }

    [Fact]
    public void Invalid_or_missing_aggregated_metrics_and_waits_are_rejected()
    {
        var validRow = new AggregatedRuntimeRow(1, 42, 420, 0, 10, 20, 30, 40);
        var baseBatch = new AggregatedWorkloadBatch(
            true,
            "epoch-1",
            CompleteWindow,
            [validRow],
            [
                new AggregatedWaitRow(1, 420, 0, 6, "Buffer IO", 100),
            ]);

        var invalidRows = new[]
        {
            validRow with { Calls = null },
            validRow with { Calls = 0 },
            validRow with { CpuMs = null },
            validRow with { CpuMs = double.NaN },
            validRow with { CpuMs = double.PositiveInfinity },
            validRow with { CpuMs = -0.1 },
            validRow with { DurationMs = null },
            validRow with { ReadPages = double.NegativeInfinity },
        };
        foreach (var row in invalidRows)
        {
            Assert.Throws<WorkloadValidationException>(
                () => WorkloadAggregator.Aggregate(baseBatch with { Runtime = [row] }));
        }

        var invalidWaitRows = new[]
        {
            baseBatch.Waits[0] with { WaitCategory = null },
            baseBatch.Waits[0] with { WaitCategory = -1 },
            baseBatch.Waits[0] with { CategoryName = null },
            baseBatch.Waits[0] with { CategoryName = " " },
            baseBatch.Waits[0] with { WaitMs = null },
            baseBatch.Waits[0] with { WaitMs = double.NaN },
            baseBatch.Waits[0] with { WaitMs = -1 },
        };
        foreach (var row in invalidWaitRows)
        {
            Assert.Throws<WorkloadValidationException>(
                () => WorkloadAggregator.Aggregate(baseBatch with { Waits = [row] }));
        }

        var conflictingCategory = baseBatch with
        {
            Waits =
            [
                new AggregatedWaitRow(1, 420, 0, 6, "Buffer IO", 100),
                new AggregatedWaitRow(1, 420, 0, 7, "Buffer IO", 50),
            ],
        };
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadAggregator.Aggregate(conflictingCategory));

        var conflictingName = baseBatch with
        {
            Waits =
            [
                new AggregatedWaitRow(1, 420, 0, 6, "Buffer IO", 100),
                new AggregatedWaitRow(1, 420, 0, 6, "Lock", 50),
            ],
        };
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadAggregator.Aggregate(conflictingName));

        var invalidWaitTotal = baseBatch with
        {
            Waits = [baseBatch.Waits[0] with { WaitMs = double.PositiveInfinity }],
        };
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadAggregator.Aggregate(invalidWaitTotal));
    }

    [Fact]
    public void Non_synthetic_and_out_of_range_scope_values_are_rejected()
    {
        var raw = TestFixtures.RawOrders();
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadAggregator.Aggregate(raw with { Synthetic = false }));

        var badWindow = raw with
        {
            Window = raw.Window with { EndUtc = raw.Window.StartUtc },
        };
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadAggregator.Aggregate(badWindow));

        var nonUtcWindow = raw with
        {
            Window = new WorkloadWindow(
                new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.FromHours(2)),
                new DateTimeOffset(2026, 1, 5, 12, 0, 0, TimeSpan.FromHours(2)),
                true),
        };
        Assert.Throws<WorkloadValidationException>(
            () => WorkloadAggregator.Aggregate(nonUtcWindow));
    }

    [Fact]
    public void Epoch_aware_counter_delta_handles_resets_and_missing_samples()
    {
        Assert.Equal(14, CounterDelta.Between(10, 24));
        Assert.Equal(0, CounterDelta.Between(10, 10));
        Assert.Null(CounterDelta.Between(10, 1));
        Assert.Null(CounterDelta.Between(5, 7, false));
        Assert.Null(CounterDelta.Between(null, 5));
        Assert.Null(CounterDelta.Between(5, null));
        Assert.Null(CounterDelta.Between(-1, 5));
        Assert.Null(CounterDelta.Between(1, double.PositiveInfinity));
        Assert.Null(CounterDelta.Between(1, double.NaN));
    }

    [Fact]
    public void Regression_screen_matches_reference_and_ignores_growth_alone()
    {
        Assert.False(RegressionScreen.IsRegression(
            new WorkloadMetrics(100, 0, 50000, 0),
            new WorkloadMetrics(400, 0, 200000, 0)));
        Assert.True(RegressionScreen.IsRegression(
            new WorkloadMetrics(100, 0, 50000, 0),
            new WorkloadMetrics(100, 0, 100000, 0)));
        Assert.Null(RegressionScreen.IsRegression(
            new WorkloadMetrics(10, 0, 50000, 0),
            new WorkloadMetrics(100, 0, 100000, 0)));
        Assert.Null(RegressionScreen.IsRegression(
            new WorkloadMetrics(100, 0, 0, 0),
            new WorkloadMetrics(100, 0, 100000, 0)));
    }

    [Fact]
    public void Exposure_formula_rounds_and_suppresses_missing_denominators()
    {
        var overall = new WorkloadMetrics(4200, 180000, 1200000, 12000000);
        var q42 = new WorkloadMetrics(1200, 36000, 240000, 1800000);
        var q77 = new WorkloadMetrics(3000, 144000, 960000, 10200000);

        Assert.Equal(18.5, WorkloadExposure.Calculate(q42, overall, true));
        Assert.Equal(81.5, WorkloadExposure.Calculate(q77, overall, true));
        Assert.Null(WorkloadExposure.Calculate(q42, overall, false));
        Assert.Null(WorkloadExposure.Calculate(
            q42,
            overall with { CpuMs = 0 },
            true));
        Assert.Null(WorkloadExposure.Calculate(
            q42,
            overall with { ReadPages = 0 },
            true));
        Assert.Null(WorkloadExposure.Calculate(
            q42,
            overall with { DurationMs = 0 },
            true));
        Assert.Null(WorkloadExposure.Calculate(
            q42 with { CpuMs = double.NaN },
            overall,
            true));
    }
}
