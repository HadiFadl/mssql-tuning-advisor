using System.Collections.ObjectModel;

namespace Advisor.Core.Workload;

public enum WorkloadInputFormat
{
    RawMicroseconds,
    AggregatedMilliseconds,
}

public sealed class WorkloadValidationException : Exception
{
    public WorkloadValidationException(string message)
        : base(message)
    {
    }

    public WorkloadValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed record WorkloadWindow(DateTimeOffset StartUtc, DateTimeOffset EndUtc, bool Complete)
{
    public void Validate()
    {
        if (StartUtc.Offset != TimeSpan.Zero || EndUtc.Offset != TimeSpan.Zero)
        {
            throw new WorkloadValidationException("Workload window boundaries must be UTC.");
        }

        if (EndUtc <= StartUtc)
        {
            throw new WorkloadValidationException("Workload window must have a positive half-open duration.");
        }
    }
}

public readonly record struct WorkloadMetrics(
    long Calls,
    double CpuMs,
    double DurationMs,
    double ReadPages)
{
    public static WorkloadMetrics Zero => new(0, 0, 0, 0);

    public double? MeanDurationMs => Calls > 0 ? DurationMs / Calls : null;

    public bool IsFinite =>
        double.IsFinite(CpuMs)
        && double.IsFinite(DurationMs)
        && double.IsFinite(ReadPages);

    public WorkloadMetrics Add(WorkloadMetrics other) =>
        new(
            checked(Calls + other.Calls),
            CpuMs + other.CpuMs,
            DurationMs + other.DurationMs,
            ReadPages + other.ReadPages);
}

public readonly record struct PlanIdentityKey(string DbEpoch, long PlanId);

public readonly record struct RuntimeGrainKey(
    string DbEpoch,
    long PlanId,
    long IntervalId,
    int ExecutionType);

public readonly record struct WaitGrainKey(
    string DbEpoch,
    long PlanId,
    long IntervalId,
    int ExecutionType,
    string Category)
{
    public RuntimeGrainKey RuntimeKey => new(DbEpoch, PlanId, IntervalId, ExecutionType);
}

public interface IWorkloadBatch
{
    bool Synthetic { get; }

    string DbEpoch { get; }

    WorkloadWindow Window { get; }

    WorkloadInputFormat Format { get; }
}

public sealed record RawRuntimeRow(
    long IntervalId,
    long QueryId,
    long PlanId,
    int ExecutionType,
    long? CountExecutions,
    double? AvgCpuTimeMicroseconds,
    double? AvgDurationMicroseconds,
    double? AvgLogicalIoReads);

public sealed record RawWaitRow(
    long IntervalId,
    long PlanId,
    int ExecutionType,
    string? Category,
    double? TotalQueryWaitTimeMs);

public sealed record RawWorkloadBatch(
    bool Synthetic,
    string DbEpoch,
    WorkloadWindow Window,
    IReadOnlyList<RawRuntimeRow> Runtime,
    IReadOnlyList<RawWaitRow> Waits) : IWorkloadBatch
{
    public WorkloadInputFormat Format => WorkloadInputFormat.RawMicroseconds;
}

public sealed record AggregatedRuntimeRow(
    long IntervalId,
    long QueryId,
    long PlanId,
    int ExecutionType,
    long? Calls,
    double? CpuMs,
    double? DurationMs,
    double? ReadPages);

public sealed record AggregatedWaitRow(
    long IntervalId,
    long PlanId,
    int ExecutionType,
    int? WaitCategory,
    string? CategoryName,
    double? WaitMs);

public sealed record AggregatedWorkloadBatch(
    bool Synthetic,
    string DbEpoch,
    WorkloadWindow Window,
    IReadOnlyList<AggregatedRuntimeRow> Runtime,
    IReadOnlyList<AggregatedWaitRow> Waits) : IWorkloadBatch
{
    public WorkloadInputFormat Format => WorkloadInputFormat.AggregatedMilliseconds;
}

public sealed class WorkloadRollup
{
    internal WorkloadRollup(
        WorkloadInputFormat inputFormat,
        string dbEpoch,
        WorkloadWindow window,
        IDictionary<RuntimeGrainKey, WorkloadMetrics> runtime,
        IDictionary<WaitGrainKey, double> waits,
        IDictionary<PlanIdentityKey, long> queryByPlan)
    {
        InputFormat = inputFormat;
        DbEpoch = dbEpoch;
        Window = window;
        Runtime = new ReadOnlyDictionary<RuntimeGrainKey, WorkloadMetrics>(
            new Dictionary<RuntimeGrainKey, WorkloadMetrics>(runtime));
        Waits = new ReadOnlyDictionary<WaitGrainKey, double>(
            new Dictionary<WaitGrainKey, double>(waits));
        QueryByPlan = new ReadOnlyDictionary<PlanIdentityKey, long>(
            new Dictionary<PlanIdentityKey, long>(queryByPlan));
    }

    public WorkloadInputFormat InputFormat { get; }

    public string DbEpoch { get; }

    public WorkloadWindow Window { get; }

    public IReadOnlyDictionary<RuntimeGrainKey, WorkloadMetrics> Runtime { get; }

    public IReadOnlyDictionary<WaitGrainKey, double> Waits { get; }

    public IReadOnlyDictionary<PlanIdentityKey, long> QueryByPlan { get; }

    /// <summary>
    /// Replaces every completed runtime grain and its waits in one scope with the supplied retry.
    /// Existing grains are never incremented.
    /// </summary>
    public WorkloadRollup ReplaceGrains(WorkloadRollup captured)
    {
        ArgumentNullException.ThrowIfNull(captured);

        if (!string.Equals(DbEpoch, captured.DbEpoch, StringComparison.Ordinal))
        {
            throw new WorkloadValidationException("Replay must stay within the same database epoch.");
        }

        if (Window != captured.Window)
        {
            throw new WorkloadValidationException("Replay must stay within the same workload window.");
        }

        if (InputFormat != captured.InputFormat)
        {
            throw new WorkloadValidationException("Replay must use the same workload input format.");
        }

        var runtime = new Dictionary<RuntimeGrainKey, WorkloadMetrics>(Runtime);
        foreach (var entry in captured.Runtime)
        {
            runtime[entry.Key] = entry.Value;
        }

        var replacedRuntimeKeys = captured.Runtime.Keys.ToHashSet();
        var waits = new Dictionary<WaitGrainKey, double>();
        foreach (var entry in Waits)
        {
            if (!replacedRuntimeKeys.Contains(entry.Key.RuntimeKey))
            {
                waits[entry.Key] = entry.Value;
            }
        }

        foreach (var entry in captured.Waits)
        {
            waits[entry.Key] = entry.Value;
        }

        var queryByPlan = new Dictionary<PlanIdentityKey, long>(QueryByPlan);
        foreach (var entry in captured.QueryByPlan)
        {
            if (queryByPlan.TryGetValue(entry.Key, out var existing) && existing != entry.Value)
            {
                throw new WorkloadValidationException(
                    $"Plan {entry.Key.PlanId} is already bound to query {existing} in epoch {entry.Key.DbEpoch}.");
            }

            queryByPlan[entry.Key] = entry.Value;
        }

        return new WorkloadRollup(InputFormat, DbEpoch, Window, runtime, waits, queryByPlan);
    }
}
