namespace Advisor.Core.Workload;

public static class WorkloadAggregator
{
    public static WorkloadRollup Aggregate(IWorkloadBatch batch) =>
        batch switch
        {
            RawWorkloadBatch raw => Aggregate(raw),
            AggregatedWorkloadBatch aggregated => Aggregate(aggregated),
            null => throw new WorkloadValidationException("Workload batch is required."),
            _ => throw new WorkloadValidationException("Unsupported workload batch type."),
        };

    public static WorkloadRollup Aggregate(RawWorkloadBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ValidateScope(batch.Synthetic, batch.DbEpoch, batch.Window);
        EnsureLists(batch.Runtime, batch.Waits);

        var runtime = new Dictionary<RuntimeGrainKey, WorkloadMetrics>();
        var waits = new Dictionary<WaitGrainKey, double>();
        var queryByPlan = new Dictionary<PlanIdentityKey, long>();

        foreach (var row in batch.Runtime)
        {
            if (row is null)
            {
                throw new WorkloadValidationException("Runtime row is required.");
            }

            ValidateIds(row.IntervalId, row.QueryId, row.PlanId, row.ExecutionType);
            var count = RequireCount(row.CountExecutions, "count_executions");
            var cpuMicroseconds = RequireMetric(row.AvgCpuTimeMicroseconds, "avg_cpu_time");
            var durationMicroseconds = RequireMetric(row.AvgDurationMicroseconds, "avg_duration");
            var readPages = RequireMetric(row.AvgLogicalIoReads, "avg_logical_io_reads");

            var contribution = new WorkloadMetrics(
                count,
                count * cpuMicroseconds / 1000.0,
                count * durationMicroseconds / 1000.0,
                count * readPages);
            EnsureFiniteContribution(contribution);

            var key = new RuntimeGrainKey(batch.DbEpoch, row.PlanId, row.IntervalId, row.ExecutionType);
            BindPlan(queryByPlan, batch.DbEpoch, row.PlanId, row.QueryId);
            runtime[key] = runtime.TryGetValue(key, out var existing)
                ? AddFinite(existing, contribution)
                : contribution;
        }

        foreach (var row in batch.Waits)
        {
            if (row is null)
            {
                throw new WorkloadValidationException("Wait row is required.");
            }

            ValidateWaitIds(row.IntervalId, row.PlanId, row.ExecutionType);
            var category = RequireCategory(row.Category, "category");
            var waitMs = RequireMetric(row.TotalQueryWaitTimeMs, "total_query_wait_time_ms");

            var key = new WaitGrainKey(batch.DbEpoch, row.PlanId, row.IntervalId, row.ExecutionType, category);
            waits[key] = waits.TryGetValue(key, out var existing)
                ? AddWaitFinite(existing, waitMs)
                : waitMs;
        }

        return new WorkloadRollup(
            WorkloadInputFormat.RawMicroseconds,
            batch.DbEpoch,
            batch.Window,
            runtime,
            waits,
            queryByPlan);
    }

    public static WorkloadRollup Aggregate(AggregatedWorkloadBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ValidateScope(batch.Synthetic, batch.DbEpoch, batch.Window);
        EnsureLists(batch.Runtime, batch.Waits);

        var runtime = new Dictionary<RuntimeGrainKey, WorkloadMetrics>();
        var waits = new Dictionary<WaitGrainKey, double>();
        var queryByPlan = new Dictionary<PlanIdentityKey, long>();
        var categoryIdByName = new Dictionary<string, int>(StringComparer.Ordinal);
        var categoryNameById = new Dictionary<int, string>();

        foreach (var row in batch.Runtime)
        {
            if (row is null)
            {
                throw new WorkloadValidationException("Runtime row is required.");
            }

            ValidateIds(row.IntervalId, row.QueryId, row.PlanId, row.ExecutionType);
            var calls = RequireCount(row.Calls, "calls");
            var cpuMs = RequireMetric(row.CpuMs, "cpu_ms");
            var durationMs = RequireMetric(row.DurationMs, "duration_ms");
            var readPages = RequireMetric(row.ReadPages, "read_pages");

            var contribution = new WorkloadMetrics(calls, cpuMs, durationMs, readPages);
            EnsureFiniteContribution(contribution);

            var key = new RuntimeGrainKey(batch.DbEpoch, row.PlanId, row.IntervalId, row.ExecutionType);
            BindPlan(queryByPlan, batch.DbEpoch, row.PlanId, row.QueryId);
            runtime[key] = runtime.TryGetValue(key, out var existing)
                ? AddFinite(existing, contribution)
                : contribution;
        }

        foreach (var row in batch.Waits)
        {
            if (row is null)
            {
                throw new WorkloadValidationException("Wait row is required.");
            }

            ValidateWaitIds(row.IntervalId, row.PlanId, row.ExecutionType);
            var categoryId = row.WaitCategory
                ?? throw new WorkloadValidationException("Wait category id is required.");
            if (categoryId < 0)
            {
                throw new WorkloadValidationException("Wait category id must be non-negative.");
            }

            var categoryName = RequireCategory(row.CategoryName, "category_name");
            ValidateCategoryIdentity(categoryIdByName, categoryNameById, categoryId, categoryName);
            var waitMs = RequireMetric(row.WaitMs, "wait_ms");

            var key = new WaitGrainKey(
                batch.DbEpoch,
                row.PlanId,
                row.IntervalId,
                row.ExecutionType,
                categoryName);
            waits[key] = waits.TryGetValue(key, out var existing)
                ? AddWaitFinite(existing, waitMs)
                : waitMs;
        }

        return new WorkloadRollup(
            WorkloadInputFormat.AggregatedMilliseconds,
            batch.DbEpoch,
            batch.Window,
            runtime,
            waits,
            queryByPlan);
    }

    private static void ValidateScope(bool synthetic, string dbEpoch, WorkloadWindow window)
    {
        if (!synthetic)
        {
            throw new WorkloadValidationException("Only synthetic workload inputs are accepted.");
        }

        if (string.IsNullOrWhiteSpace(dbEpoch))
        {
            throw new WorkloadValidationException("Database epoch is required.");
        }

        if (window is null)
        {
            throw new WorkloadValidationException("Workload window is required.");
        }

        window.Validate();
    }

    private static void EnsureLists<TRuntime, TWait>(
        IReadOnlyList<TRuntime>? runtime,
        IReadOnlyList<TWait>? waits)
    {
        if (runtime is null || waits is null)
        {
            throw new WorkloadValidationException("Runtime and wait collections are required.");
        }
    }

    private static void ValidateIds(long intervalId, long queryId, long planId, int executionType)
    {
        if (intervalId <= 0)
        {
            throw new WorkloadValidationException("Interval id must be positive.");
        }

        if (queryId <= 0)
        {
            throw new WorkloadValidationException("Query id must be positive.");
        }

        if (planId <= 0)
        {
            throw new WorkloadValidationException("Plan id must be positive.");
        }

        if (executionType < 0)
        {
            throw new WorkloadValidationException("Execution type must be non-negative.");
        }
    }

    private static void ValidateWaitIds(long intervalId, long planId, int executionType)
    {
        if (intervalId <= 0)
        {
            throw new WorkloadValidationException("Interval id must be positive.");
        }

        if (planId <= 0)
        {
            throw new WorkloadValidationException("Plan id must be positive.");
        }

        if (executionType < 0)
        {
            throw new WorkloadValidationException("Execution type must be non-negative.");
        }
    }

    private static long RequireCount(long? value, string field)
    {
        if (value is null || value.Value < 1)
        {
            throw new WorkloadValidationException($"{field} must be a positive integer.");
        }

        return value.Value;
    }

    private static double RequireMetric(double? value, string field)
    {
        if (value is null)
        {
            throw new WorkloadValidationException($"Incomplete metric: {field} is required.");
        }

        var metric = value.Value;
        if (!double.IsFinite(metric) || metric < 0)
        {
            throw new WorkloadValidationException($"Incomplete metric: {field} must be finite and non-negative.");
        }

        return metric;
    }

    private static string RequireCategory(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new WorkloadValidationException($"{field} is required.");
        }

        return value;
    }

    private static void BindPlan(
        IDictionary<PlanIdentityKey, long> queryByPlan,
        string dbEpoch,
        long planId,
        long queryId)
    {
        var key = new PlanIdentityKey(dbEpoch, planId);
        if (queryByPlan.TryGetValue(key, out var existing) && existing != queryId)
        {
            throw new WorkloadValidationException(
                $"Plan {planId} is assigned to both query {existing} and query {queryId} in epoch {dbEpoch}.");
        }

        queryByPlan[key] = queryId;
    }

    private static void ValidateCategoryIdentity(
        IDictionary<string, int> categoryIdByName,
        IDictionary<int, string> categoryNameById,
        int categoryId,
        string categoryName)
    {
        if (categoryIdByName.TryGetValue(categoryName, out var knownId) && knownId != categoryId)
        {
            throw new WorkloadValidationException(
                $"Wait category '{categoryName}' has conflicting ids {knownId} and {categoryId}.");
        }

        if (categoryNameById.TryGetValue(categoryId, out var knownName)
            && !string.Equals(knownName, categoryName, StringComparison.Ordinal))
        {
            throw new WorkloadValidationException(
                $"Wait category id {categoryId} has conflicting names '{knownName}' and '{categoryName}'.");
        }

        categoryIdByName[categoryName] = categoryId;
        categoryNameById[categoryId] = categoryName;
    }

    private static void EnsureFiniteContribution(WorkloadMetrics contribution)
    {
        if (!contribution.IsFinite)
        {
            throw new WorkloadValidationException("Aggregated workload metrics must be finite.");
        }
    }

    private static WorkloadMetrics AddFinite(WorkloadMetrics existing, WorkloadMetrics addition)
    {
        var total = existing.Add(addition);
        EnsureFiniteContribution(total);
        return total;
    }

    private static double AddWaitFinite(double existing, double addition)
    {
        var total = existing + addition;
        if (!double.IsFinite(total))
        {
            throw new WorkloadValidationException("Aggregated wait time must be finite.");
        }

        return total;
    }
}
