using Advisor.Core.Rules;
using Advisor.Core.Workload;

namespace Advisor.Api;

/// <summary>
/// Parses the injected synthetic fixture once with the Core workload and diagnostic engines.
/// The API only projects these results; it does not recompute metrics or diagnostic rules.
/// </summary>
public sealed class DemoSnapshot
{
    internal DemoSnapshot(
        WorkloadRollup rollup,
        WorkloadAnalysis analysis,
        IReadOnlyDictionary<long, DiagnosticCase> diagnosticCases,
        IReadOnlyList<DiagnosticFinding> findings)
    {
        Rollup = rollup;
        Analysis = analysis;
        DiagnosticCases = diagnosticCases;
        Findings = findings;
        FindingsById = findings.ToDictionary(
            finding => finding.Finding.FindingId,
            StringComparer.Ordinal);
        FindingsByQueryId = findings.ToDictionary(
            finding => finding.Finding.QueryId);
    }

    public WorkloadRollup Rollup { get; }

    public WorkloadAnalysis Analysis { get; }

    public IReadOnlyDictionary<long, DiagnosticCase> DiagnosticCases { get; }

    public IReadOnlyList<DiagnosticFinding> Findings { get; }

    public IReadOnlyDictionary<string, DiagnosticFinding> FindingsById { get; }

    public IReadOnlyDictionary<long, DiagnosticFinding> FindingsByQueryId { get; }

    public string InputFormat => AnalysisQueries.InputFormat(Rollup.InputFormat);
}

public sealed class DemoDataService
{
    private readonly Lazy<DemoSnapshot> _snapshot;

    public DemoDataService(IDemoFixtureSource fixtureSource)
    {
        ArgumentNullException.ThrowIfNull(fixtureSource);
        _snapshot = new Lazy<DemoSnapshot>(
            () => CreateSnapshot(fixtureSource.Load()),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public DemoSnapshot GetSnapshot() => _snapshot.Value;

    private static DemoSnapshot CreateSnapshot(DemoFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        var batch = WorkloadJsonReader.Read(fixture.WorkloadJson);
        var rollup = WorkloadAggregator.Aggregate(batch);
        var analysis = WorkloadAnalysis.Create(rollup);
        var cases = fixture.DiagnosticCaseJson is null
            ? DiagnosticCaseJsonReader.ReadCases(fixture.WorkloadJson)
            : DiagnosticCaseJsonReader.ReadCases(fixture.DiagnosticCaseJson);
        var findings = DiagnosticEngine.AnalyzeAll(analysis, cases);
        return new DemoSnapshot(rollup, analysis, cases, findings);
    }
}

internal static class AnalysisQueries
{
    public static string InputFormat(WorkloadInputFormat format) =>
        format switch
        {
            WorkloadInputFormat.RawMicroseconds => "raw_microseconds",
            WorkloadInputFormat.AggregatedMilliseconds => "aggregated_milliseconds",
            _ => throw new InvalidOperationException("Unsupported workload input format."),
        };
}
