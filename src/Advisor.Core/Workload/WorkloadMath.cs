namespace Advisor.Core.Workload;

public static class CounterDelta
{
    /// <summary>
    /// Subtracts cumulative samples only within the same source lifetime. A reset,
    /// missing sample or epoch change yields an unknown delta instead of zero.
    /// </summary>
    public static double? Between(double? previous, double? current, bool sameEpoch = true)
    {
        if (!sameEpoch || previous is null || current is null)
        {
            return null;
        }

        var before = previous.Value;
        var after = current.Value;
        if (!double.IsFinite(before) || !double.IsFinite(after) || before < 0 || after < before)
        {
            return null;
        }

        return after - before;
    }
}

public static class WorkloadExposure
{
    private const double CpuWeight = 0.5;
    private const double ReadWeight = 0.3;
    private const double DurationWeight = 0.2;

    /// <summary>
    /// Priority points describe observed workload exposure, not predicted savings.
    /// Incomplete capture or a zero denominator suppresses the score.
    /// </summary>
    public static double? Calculate(WorkloadMetrics query, WorkloadMetrics overall, bool complete)
    {
        if (!complete || !query.IsFinite || !overall.IsFinite)
        {
            return null;
        }

        if (overall.CpuMs <= 0 || overall.ReadPages <= 0 || overall.DurationMs <= 0)
        {
            return null;
        }

        if (query.CpuMs < 0 || query.ReadPages < 0 || query.DurationMs < 0)
        {
            return null;
        }

        var points = 100 * (
            CpuWeight * query.CpuMs / overall.CpuMs
            + ReadWeight * query.ReadPages / overall.ReadPages
            + DurationWeight * query.DurationMs / overall.DurationMs);

        if (!double.IsFinite(points))
        {
            return null;
        }

        return Math.Round(points, 6);
    }
}

public static class RegressionScreen
{
    public const long MinimumCalls = 30;
    public const double MinimumDurationRatio = 1.5;
    public const double MinimumAddedDurationMs = 30000;

    /// <summary>
    /// Screen matched windows for a duration regression. The caller must supply the
    /// same workload class, context and execution type. Growth alone is not regression.
    /// </summary>
    public static bool? IsRegression(WorkloadMetrics before, WorkloadMetrics after)
    {
        if (!before.IsFinite || !after.IsFinite
            || before.Calls < 0 || after.Calls < 0
            || before.DurationMs < 0 || after.DurationMs < 0)
        {
            return null;
        }

        if (before.Calls < MinimumCalls || after.Calls < MinimumCalls)
        {
            return null;
        }

        var beforeMean = before.DurationMs / before.Calls;
        var afterMean = after.DurationMs / after.Calls;
        if (beforeMean <= 0)
        {
            return null;
        }

        return afterMean >= MinimumDurationRatio * beforeMean
            && (afterMean - beforeMean) * after.Calls >= MinimumAddedDurationMs;
    }
}
