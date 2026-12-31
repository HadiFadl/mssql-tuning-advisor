using System.Collections.ObjectModel;

namespace Advisor.Core.Workload;

public sealed class QueryExecutionInterval
{
    internal QueryExecutionInterval(
        int executionType,
        WorkloadMetrics metrics,
        IDictionary<string, double>? waitMilliseconds)
    {
        ExecutionType = executionType;
        Metrics = metrics;
        WaitMilliseconds = waitMilliseconds is null
            ? null
            : new ReadOnlyDictionary<string, double>(new Dictionary<string, double>(waitMilliseconds));
    }

    public int ExecutionType { get; }

    public WorkloadMetrics Metrics { get; }

    /// <summary>Wait totals by category for this interval and execution type, or null when no wait capture exists.</summary>
    public IReadOnlyDictionary<string, double>? WaitMilliseconds { get; }
}

public sealed class QueryIntervalSummary
{
    internal QueryIntervalSummary(long intervalId, IEnumerable<QueryExecutionInterval> executions)
    {
        IntervalId = intervalId;
        Executions = executions.OrderBy(execution => execution.ExecutionType).ToArray();
    }

    public long IntervalId { get; }

    public IReadOnlyList<QueryExecutionInterval> Executions { get; }
}

public sealed class QueryWorkloadSummary
{
    internal QueryWorkloadSummary(
        long queryId,
        WorkloadMetrics regular,
        IDictionary<int, WorkloadMetrics> executionTypes,
        IDictionary<string, double>? waitMilliseconds,
        double? exposurePoints,
        IEnumerable<long> planIds,
        IEnumerable<long> regularIntervalIds,
        IEnumerable<QueryIntervalSummary> intervals)
    {
        QueryId = queryId;
        Regular = regular;
        ExecutionTypes = new ReadOnlyDictionary<int, WorkloadMetrics>(
            new Dictionary<int, WorkloadMetrics>(executionTypes));
        WaitMilliseconds = waitMilliseconds is null
            ? null
            : new ReadOnlyDictionary<string, double>(new Dictionary<string, double>(waitMilliseconds));
        MeanDurationMs = regular.MeanDurationMs;
        ExposurePoints = exposurePoints;
        PlanIds = planIds.Order().ToArray();
        RegularIntervalIds = regularIntervalIds.Order().ToArray();
        Intervals = intervals.OrderBy(interval => interval.IntervalId).ToArray();
    }

    public long QueryId { get; }

    public WorkloadMetrics Regular { get; }

    public IReadOnlyDictionary<int, WorkloadMetrics> ExecutionTypes { get; }

    /// <summary>Regular-call waits by category, or null when no matching wait capture exists.</summary>
    public IReadOnlyDictionary<string, double>? WaitMilliseconds { get; }

    public double? MeanDurationMs { get; }

    public double? ExposurePoints { get; }

    public IReadOnlyList<long> PlanIds { get; }

    public IReadOnlyList<long> RegularIntervalIds { get; }

    /// <summary>Per-interval execution and wait breakdown, ordered by interval then execution type.</summary>
    public IReadOnlyList<QueryIntervalSummary> Intervals { get; }
}

public sealed class WorkloadAnalysis
{
    private WorkloadAnalysis(
        string dbEpoch,
        WorkloadWindow window,
        WorkloadMetrics allRegular,
        IReadOnlyList<QueryWorkloadSummary> queries)
    {
        DbEpoch = dbEpoch;
        Window = window;
        AllRegular = allRegular;
        Queries = queries;
    }

    public string DbEpoch { get; }

    public WorkloadWindow Window { get; }

    public WorkloadMetrics AllRegular { get; }

    /// <summary>Regular work summaries ordered by exposure, then available raw cost.</summary>
    public IReadOnlyList<QueryWorkloadSummary> Queries { get; }

    public QueryWorkloadSummary? FindQuery(long queryId) =>
        Queries.FirstOrDefault(query => query.QueryId == queryId);

    public static WorkloadAnalysis Create(WorkloadRollup rollup)
    {
        ArgumentNullException.ThrowIfNull(rollup);

        var metricsByQuery = new Dictionary<long, Dictionary<int, WorkloadMetrics>>();
        var intervalMetricsByQuery = new Dictionary<long, Dictionary<long, Dictionary<int, WorkloadMetrics>>>();
        var planIdsByQuery = new Dictionary<long, HashSet<long>>();
        var regularIntervals = new Dictionary<long, HashSet<long>>();
        var regularGrainKeys = new Dictionary<RuntimeGrainKey, long>();

        foreach (var entry in rollup.Runtime)
        {
            var planKey = new PlanIdentityKey(entry.Key.DbEpoch, entry.Key.PlanId);
            var queryId = rollup.QueryByPlan[planKey];
            if (!metricsByQuery.TryGetValue(queryId, out var byExecutionType))
            {
                byExecutionType = new Dictionary<int, WorkloadMetrics>();
                metricsByQuery[queryId] = byExecutionType;
            }

            byExecutionType[entry.Key.ExecutionType] = byExecutionType.TryGetValue(
                entry.Key.ExecutionType,
                out var existing)
                ? existing.Add(entry.Value)
                : entry.Value;

            if (!intervalMetricsByQuery.TryGetValue(queryId, out var byInterval))
            {
                byInterval = new Dictionary<long, Dictionary<int, WorkloadMetrics>>();
                intervalMetricsByQuery[queryId] = byInterval;
            }

            if (!byInterval.TryGetValue(entry.Key.IntervalId, out var intervalExecutionTypes))
            {
                intervalExecutionTypes = new Dictionary<int, WorkloadMetrics>();
                byInterval[entry.Key.IntervalId] = intervalExecutionTypes;
            }

            intervalExecutionTypes[entry.Key.ExecutionType] =
                intervalExecutionTypes.TryGetValue(entry.Key.ExecutionType, out var intervalExisting)
                    ? intervalExisting.Add(entry.Value)
                    : entry.Value;

            if (!planIdsByQuery.TryGetValue(queryId, out var planIds))
            {
                planIds = new HashSet<long>();
                planIdsByQuery[queryId] = planIds;
            }

            planIds.Add(entry.Key.PlanId);

            if (entry.Key.ExecutionType == 0)
            {
                regularGrainKeys[entry.Key] = queryId;
                if (!regularIntervals.TryGetValue(queryId, out var intervals))
                {
                    intervals = new HashSet<long>();
                    regularIntervals[queryId] = intervals;
                }

                intervals.Add(entry.Key.IntervalId);
            }
        }

        // Queries without regular grains still belong to the retained execution
        // categories, even though they have no ranking score.
        foreach (var plan in rollup.QueryByPlan)
        {
            var queryId = plan.Value;
            if (!metricsByQuery.ContainsKey(queryId))
            {
                metricsByQuery[queryId] = new Dictionary<int, WorkloadMetrics>();
            }

            if (!planIdsByQuery.TryGetValue(queryId, out var planIds))
            {
                planIds = new HashSet<long>();
                planIdsByQuery[queryId] = planIds;
            }

            planIds.Add(plan.Key.PlanId);
        }

        var waitsByQuery = new Dictionary<long, Dictionary<string, double>>();
        var intervalWaitsByQuery = new Dictionary<long, Dictionary<RuntimeGrainKey, Dictionary<string, double>>>();
        foreach (var entry in rollup.Waits)
        {
            if (!regularGrainKeys.TryGetValue(entry.Key.RuntimeKey, out var queryId))
            {
                var historyQueryId = ResolveQuery(rollup.QueryByPlan, entry.Key.DbEpoch, entry.Key.PlanId);
                if (historyQueryId is null)
                {
                    continue;
                }

                if (!intervalMetricsByQuery.TryGetValue(
                        historyQueryId.Value,
                        out var waitQueryIntervals)
                    || !waitQueryIntervals.TryGetValue(entry.Key.IntervalId, out var waitExecutions)
                    || !waitExecutions.ContainsKey(entry.Key.ExecutionType))
                {
                    continue;
                }

                AddHistoryWait(
                    intervalWaitsByQuery,
                    historyQueryId.Value,
                    entry.Key.RuntimeKey,
                    entry.Key.Category,
                    entry.Value);
                continue;
            }

            if (!waitsByQuery.TryGetValue(queryId, out var waits))
            {
                waits = new Dictionary<string, double>(StringComparer.Ordinal);
                waitsByQuery[queryId] = waits;
            }

            waits[entry.Key.Category] = waits.TryGetValue(entry.Key.Category, out var existing)
                ? existing + entry.Value
                : entry.Value;

            AddHistoryWait(intervalWaitsByQuery, queryId, entry.Key.RuntimeKey, entry.Key.Category, entry.Value);
        }

        var allRegular = WorkloadMetrics.Zero;
        foreach (var byExecutionType in metricsByQuery.Values)
        {
            if (byExecutionType.TryGetValue(0, out var regular))
            {
                allRegular = allRegular.Add(regular);
            }
        }

        var summaries = new List<QueryWorkloadSummary>(metricsByQuery.Count);
        foreach (var entry in metricsByQuery)
        {
            var queryId = entry.Key;
            var byExecutionType = entry.Value;
            var regular = byExecutionType.TryGetValue(0, out var regularMetrics)
                ? regularMetrics
                : WorkloadMetrics.Zero;
            var exposure = regular.Calls > 0
                ? WorkloadExposure.Calculate(regular, allRegular, rollup.Window.Complete)
                : null;
            var waits = waitsByQuery.TryGetValue(queryId, out var queryWaits)
                ? queryWaits
                : null;
            var intervalSummaries = BuildIntervalSummaries(
                queryId,
                intervalMetricsByQuery,
                intervalWaitsByQuery);

            summaries.Add(new QueryWorkloadSummary(
                queryId,
                regular,
                byExecutionType,
                waits,
                exposure,
                planIdsByQuery.TryGetValue(queryId, out var planIds) ? planIds : [],
                regularIntervals.TryGetValue(queryId, out var intervals) ? intervals : [],
                intervalSummaries));
        }

        summaries.Sort(CompareSummaries);
        return new WorkloadAnalysis(rollup.DbEpoch, rollup.Window, allRegular, summaries.AsReadOnly());
    }

    private static long? ResolveQuery(
        IReadOnlyDictionary<PlanIdentityKey, long> queryByPlan,
        string dbEpoch,
        long planId) =>
        queryByPlan.TryGetValue(new PlanIdentityKey(dbEpoch, planId), out var queryId)
            ? queryId
            : null;

    private static void AddHistoryWait(
        IDictionary<long, Dictionary<RuntimeGrainKey, Dictionary<string, double>>> intervalWaitsByQuery,
        long queryId,
        RuntimeGrainKey runtimeKey,
        string category,
        double waitMs)
    {
        if (!intervalWaitsByQuery.TryGetValue(queryId, out var waitsByGrain))
        {
            waitsByGrain = new Dictionary<RuntimeGrainKey, Dictionary<string, double>>();
            intervalWaitsByQuery[queryId] = waitsByGrain;
        }

        if (!waitsByGrain.TryGetValue(runtimeKey, out var categories))
        {
            categories = new Dictionary<string, double>(StringComparer.Ordinal);
            waitsByGrain[runtimeKey] = categories;
        }

        categories[category] = categories.TryGetValue(category, out var existing)
            ? existing + waitMs
            : waitMs;
    }

    private static IReadOnlyList<QueryIntervalSummary> BuildIntervalSummaries(
        long queryId,
        IReadOnlyDictionary<long, Dictionary<long, Dictionary<int, WorkloadMetrics>>> intervalMetricsByQuery,
        IReadOnlyDictionary<long, Dictionary<RuntimeGrainKey, Dictionary<string, double>>> intervalWaitsByQuery)
    {
        if (!intervalMetricsByQuery.TryGetValue(queryId, out var byInterval))
        {
            return [];
        }

        var waitsByExecution = new Dictionary<(long IntervalId, int ExecutionType), Dictionary<string, double>>();
        if (intervalWaitsByQuery.TryGetValue(queryId, out var waitsByGrain))
        {
            foreach (var wait in waitsByGrain)
            {
                var executionKey = (wait.Key.IntervalId, wait.Key.ExecutionType);
                if (!waitsByExecution.TryGetValue(executionKey, out var categoryTotals))
                {
                    categoryTotals = new Dictionary<string, double>(StringComparer.Ordinal);
                    waitsByExecution[executionKey] = categoryTotals;
                }

                foreach (var category in wait.Value)
                {
                    categoryTotals[category.Key] = categoryTotals.TryGetValue(category.Key, out var existing)
                        ? existing + category.Value
                        : category.Value;
                }
            }
        }

        var summaries = new List<QueryIntervalSummary>(byInterval.Count);
        foreach (var interval in byInterval.OrderBy(entry => entry.Key))
        {
            var executions = new List<QueryExecutionInterval>(interval.Value.Count);
            foreach (var execution in interval.Value.OrderBy(entry => entry.Key))
            {
                waitsByExecution.TryGetValue((interval.Key, execution.Key), out var waitMilliseconds);
                executions.Add(new QueryExecutionInterval(
                    execution.Key,
                    execution.Value,
                    waitMilliseconds));
            }

            summaries.Add(new QueryIntervalSummary(interval.Key, executions));
        }

        return summaries;
    }

    private static int CompareSummaries(QueryWorkloadSummary left, QueryWorkloadSummary right)
    {
        if (left.ExposurePoints.HasValue && right.ExposurePoints.HasValue)
        {
            var scoreOrder = right.ExposurePoints.Value.CompareTo(left.ExposurePoints.Value);
            if (scoreOrder != 0)
            {
                return scoreOrder;
            }
        }
        else if (left.ExposurePoints.HasValue != right.ExposurePoints.HasValue)
        {
            return left.ExposurePoints.HasValue ? -1 : 1;
        }

        var durationOrder = right.Regular.DurationMs.CompareTo(left.Regular.DurationMs);
        if (durationOrder != 0)
        {
            return durationOrder;
        }

        var cpuOrder = right.Regular.CpuMs.CompareTo(left.Regular.CpuMs);
        if (cpuOrder != 0)
        {
            return cpuOrder;
        }

        var readOrder = right.Regular.ReadPages.CompareTo(left.Regular.ReadPages);
        if (readOrder != 0)
        {
            return readOrder;
        }

        var callsOrder = right.Regular.Calls.CompareTo(left.Regular.Calls);
        if (callsOrder != 0)
        {
            return callsOrder;
        }

        return left.QueryId.CompareTo(right.QueryId);
    }
}
