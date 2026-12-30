using System.Collections.ObjectModel;

namespace Advisor.Core.Workload;

public sealed class QueryWorkloadSummary
{
    internal QueryWorkloadSummary(
        long queryId,
        WorkloadMetrics regular,
        IDictionary<int, WorkloadMetrics> executionTypes,
        IDictionary<string, double>? waitMilliseconds,
        double? exposurePoints,
        IEnumerable<long> planIds,
        IEnumerable<long> regularIntervalIds)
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
        foreach (var entry in rollup.Waits)
        {
            if (!regularGrainKeys.TryGetValue(entry.Key.RuntimeKey, out var queryId))
            {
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

            summaries.Add(new QueryWorkloadSummary(
                queryId,
                regular,
                byExecutionType,
                waits,
                exposure,
                planIdsByQuery.TryGetValue(queryId, out var planIds) ? planIds : [],
                regularIntervals.TryGetValue(queryId, out var intervals) ? intervals : []));
        }

        summaries.Sort(CompareSummaries);
        return new WorkloadAnalysis(rollup.DbEpoch, rollup.Window, allRegular, summaries.AsReadOnly());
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
