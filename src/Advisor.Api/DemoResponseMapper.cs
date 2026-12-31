using System.Globalization;
using Advisor.Core.Rules;
using Advisor.Core.Workload;

namespace Advisor.Api;

internal static class DemoResponseMapper
{
    public const string AnalysisId = "demo";

    public static WindowResponse MapWindow(WorkloadWindow window) =>
        new(FormatUtc(window.StartUtc), FormatUtc(window.EndUtc), window.Complete);

    public static MetricsResponse MapMetrics(WorkloadMetrics metrics) =>
        new(metrics.Calls, metrics.CpuMs, metrics.DurationMs, metrics.ReadPages);

    public static RankedQueryResponse MapRankedQuery(
        DemoSnapshot snapshot,
        QueryWorkloadSummary summary,
        int rank)
    {
        var finding = snapshot.FindingsByQueryId[summary.QueryId].Finding;
        return new RankedQueryResponse(
            rank,
            summary.QueryId,
            summary.ExposurePoints,
            summary.MeanDurationMs,
            MapMetrics(summary.Regular),
            summary.PlanIds,
            summary.RegularIntervalIds,
            summary.WaitMilliseconds is not null,
            CopyWaits(summary.WaitMilliseconds),
            finding.FindingId,
            QueryDetailUrl(summary.QueryId),
            QueryHistoryUrl(summary.QueryId),
            FindingUrl(finding.FindingId));
    }

    public static AnalysisSummaryResponse MapAnalysis(DemoSnapshot snapshot)
    {
        var analysis = snapshot.Analysis;
        var queries = snapshot.Analysis.Queries
            .Select((summary, index) => MapRankedQuery(snapshot, summary, index + 1))
            .ToArray();
        return new AnalysisSummaryResponse(
            Synthetic: true,
            AnalysisId,
            analysis.DbEpoch,
            MapWindow(analysis.Window),
            MapAnalysisCoverage(snapshot),
            new AnalysisTotalsResponse(MapMetrics(analysis.AllRegular)),
            queries,
            new AnalysisLinksResponse(
                "/v1/analyses/demo",
                "/v1/analyses/demo/queries",
                "/v1/analyses/demo/findings"));
    }

    public static RankedQueriesResponse MapRankedQueries(DemoSnapshot snapshot)
    {
        var queries = snapshot.Analysis.Queries
            .Select((summary, index) => MapRankedQuery(snapshot, summary, index + 1))
            .ToArray();
        return new RankedQueriesResponse(
            Synthetic: true,
            AnalysisId,
            snapshot.Analysis.DbEpoch,
            MapWindow(snapshot.Analysis.Window),
            queries);
    }

    public static QueryDetailResponse MapQueryDetail(DemoSnapshot snapshot, QueryWorkloadSummary summary)
    {
        var rank = FindRank(snapshot, summary.QueryId);
        var finding = snapshot.FindingsByQueryId[summary.QueryId].Finding;
        return new QueryDetailResponse(
            Synthetic: true,
            AnalysisId,
            snapshot.Analysis.DbEpoch,
            MapWindow(snapshot.Analysis.Window),
            summary.QueryId,
            rank,
            summary.ExposurePoints,
            summary.MeanDurationMs,
            MapMetrics(summary.Regular),
            MapExecutionTypes(summary.ExecutionTypes),
            summary.PlanIds,
            summary.RegularIntervalIds,
            summary.WaitMilliseconds is not null,
            CopyWaits(summary.WaitMilliseconds),
            new QueryLinksResponse(
                QueryDetailUrl(summary.QueryId),
                QueryHistoryUrl(summary.QueryId),
                FindingUrl(finding.FindingId)));
    }

    public static QueryHistoryResponse MapQueryHistory(DemoSnapshot snapshot, QueryWorkloadSummary summary)
    {
        var intervals = summary.Intervals
            .Select(interval => new IntervalHistoryResponse(
                interval.IntervalId,
                interval.Executions
                    .Select(execution => new HistoryExecutionResponse(
                        execution.ExecutionType,
                        MapMetrics(execution.Metrics),
                        execution.WaitMilliseconds is not null,
                        CopyWaits(execution.WaitMilliseconds)))
                    .ToArray()))
            .ToArray();
        return new QueryHistoryResponse(
            Synthetic: true,
            snapshot.Analysis.DbEpoch,
            MapWindow(snapshot.Analysis.Window),
            summary.QueryId,
            intervals,
            MapMetrics(summary.Regular),
            MapExecutionTypes(summary.ExecutionTypes),
            summary.WaitMilliseconds is not null,
            CopyWaits(summary.WaitMilliseconds));
    }

    public static FindingsResponse MapFindings(DemoSnapshot snapshot)
    {
        var rows = snapshot.Findings
            .Select(MapFindingRow)
            .ToArray();
        return new FindingsResponse(
            Synthetic: true,
            AnalysisId,
            snapshot.Analysis.DbEpoch,
            MapWindow(snapshot.Analysis.Window),
            new FindingCoverageResponse(
                snapshot.Analysis.Window.Complete,
                snapshot.InputFormat,
                snapshot.Analysis.Queries.Count,
                snapshot.Findings.Count,
                snapshot.DiagnosticCases.Count),
            rows);
    }

    public static FindingRowResponse MapFindingRow(DiagnosticFinding finding)
    {
        var record = finding.Finding;
        return new FindingRowResponse(
            record.FindingId,
            record.QueryId,
            record.PlanIds,
            record.ExposurePoints,
            record.Grade,
            record.ReviewStatus,
            finding.Action,
            record.Synthetic,
            record.CanExecute,
            FindingUrl(record.FindingId),
            FindingEvidenceUrl(record.FindingId),
            FindingRecommendationUrl(record.FindingId));
    }

    public static FindingEvidenceResponse MapEvidence(DiagnosticFinding finding)
    {
        var record = finding.Finding;
        return new FindingEvidenceResponse(
            Synthetic: true,
            record.FindingId,
            record.QueryId,
            record.Evidence,
            finding.Reasoning
                .Select(step => new ReasoningStepResponse(step.RuleId, step.Statement, step.EvidenceIds))
                .ToArray(),
            finding.Limitations,
            CanExecute: false);
    }

    public static FindingRecommendationResponse MapRecommendation(DiagnosticFinding finding)
    {
        var record = finding.Finding;
        return new FindingRecommendationResponse(
            Synthetic: true,
            record.FindingId,
            record.QueryId,
            finding.Action,
            finding.Confidence.ToString().ToLowerInvariant(),
            CanExecute: false,
            record.ReasonToAbstain,
            record.ProposedTest,
            record.Alternative,
            record.Risk,
            finding.ProposedActions
                .Select(action => new ProposedActionResponse(
                    action.Kind,
                    action.Description,
                    action.RequiresLab,
                    action.CanExecute,
                    action.EvidenceIds))
                .ToArray(),
            finding.WithheldActions
                .Select(action => new WithheldActionResponse(
                    action.Kind,
                    action.Description,
                    action.Reason,
                    action.EvidenceIds,
                    CanExecute: false))
                .ToArray(),
            finding.Rewrite is null ? null : MapRewrite(finding.Rewrite),
            finding.IndexCandidates
                .Select(candidate => new IndexCandidateResponse(
                    candidate.Keys,
                    candidate.Includes,
                    candidate.Filtered,
                    candidate.Unique,
                    candidate.CanExecute))
                .ToArray(),
            finding.IndexAnalysis is null ? null : MapIndexAnalysis(finding.IndexAnalysis),
            new ValidationResponse(record.ProposedTest, record.Validation));
    }

    public static int FindRank(DemoSnapshot snapshot, long queryId)
    {
        for (var index = 0; index < snapshot.Analysis.Queries.Count; index++)
        {
            if (snapshot.Analysis.Queries[index].QueryId == queryId)
            {
                return index + 1;
            }
        }

        throw new InvalidOperationException("Query is not part of the synthetic analysis.");
    }

    public static string QueryDetailUrl(long queryId) =>
        $"/v1/analyses/demo/queries/{queryId.ToString(CultureInfo.InvariantCulture)}";

    public static string QueryHistoryUrl(long queryId) =>
        $"/v1/queries/{queryId.ToString(CultureInfo.InvariantCulture)}/history";

    public static string FindingUrl(string findingId) =>
        $"/v1/findings/{Uri.EscapeDataString(findingId)}";

    public static string FindingEvidenceUrl(string findingId) =>
        $"{FindingUrl(findingId)}/evidence";

    public static string FindingRecommendationUrl(string findingId) =>
        $"{FindingUrl(findingId)}/recommendation";

    private static AnalysisCoverageResponse MapAnalysisCoverage(DemoSnapshot snapshot)
    {
        var intervalCount = snapshot.Analysis.Queries
            .SelectMany(query => query.RegularIntervalIds)
            .Distinct()
            .Count();
        return new AnalysisCoverageResponse(
            snapshot.Analysis.Window.Complete,
            snapshot.InputFormat,
            snapshot.Analysis.Queries.Count,
            intervalCount,
            snapshot.DiagnosticCases.Count,
            snapshot.Analysis.Queries.Any(query => query.WaitMilliseconds is not null));
    }

    private static IReadOnlyList<ExecutionTypeMetricsResponse> MapExecutionTypes(
        IReadOnlyDictionary<int, WorkloadMetrics> executionTypes) =>
        executionTypes
            .OrderBy(entry => entry.Key)
            .Select(entry => new ExecutionTypeMetricsResponse(entry.Key, MapMetrics(entry.Value)))
            .ToArray();

    private static IReadOnlyDictionary<string, double>? CopyWaits(
        IReadOnlyDictionary<string, double>? waits) =>
        waits is null
            ? null
            : waits.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    private static RewriteResponse MapRewrite(DateRangeRewrite rewrite) =>
        new(
            rewrite.ColumnId,
            rewrite.ColumnName,
            rewrite.StartParameterName,
            rewrite.EndParameterName,
            rewrite.ParameterSqlType,
            rewrite.StartUtc is null ? null : FormatUtc(rewrite.StartUtc.Value),
            rewrite.EndUtc is null ? null : FormatUtc(rewrite.EndUtc.Value),
            rewrite.MinimumYear,
            rewrite.MaximumYear,
            rewrite.PredicateText,
            rewrite.ApplicationBinding,
            rewrite.Semantics,
            rewrite.CanExecute);

    private static IndexAnalysisResponse MapIndexAnalysis(IndexCoverageAnalysis analysis) =>
        new(
            analysis.EqualityColumn,
            analysis.RangeColumn,
            analysis.Projection,
            analysis.ClusteredKey,
            analysis.HasCoveringSupport,
            analysis.HasIncompleteIndexMetadata,
            analysis.Indexes.Select(MapExistingIndex).ToArray(),
            analysis.SupportingIndexes.Select(MapExistingIndex).ToArray(),
            analysis.UsablePrefixIndexes.Select(MapExistingIndex).ToArray());

    private static ExistingIndexAnalysisResponse MapExistingIndex(ExistingIndexAnalysis index) =>
        new(
            index.Ordinal,
            index.Name,
            index.Keys,
            index.Includes,
            index.Enabled,
            index.Filtered,
            index.Hypothetical,
            index.Unique,
            index.PrimaryKey,
            index.IsClustered,
            index.MetadataComplete,
            index.ImplicitClusteredKeyColumns,
            index.LeafCoverage,
            index.MissingProjectionColumns,
            index.HasRequiredKeyOrder,
            index.IsUsable,
            index.SupportsRewrite,
            index.RejectionReasons);

    private static string FormatUtc(DateTimeOffset value)
    {
        var utc = value.UtcDateTime;
        return utc.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);
    }
}
