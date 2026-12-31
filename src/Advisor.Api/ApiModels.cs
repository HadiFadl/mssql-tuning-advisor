using System.Text.Json.Serialization;
using Advisor.Core.Rules;

namespace Advisor.Api;

public sealed record ApiError(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("status")] int Status);

public sealed record ApiErrorResponse(
    [property: JsonPropertyName("error")] ApiError Error);

public sealed record WindowResponse(
    [property: JsonPropertyName("start_utc")] string StartUtc,
    [property: JsonPropertyName("end_utc")] string EndUtc,
    [property: JsonPropertyName("complete")] bool Complete);

public sealed record MetricsResponse(
    [property: JsonPropertyName("calls")] long Calls,
    [property: JsonPropertyName("cpu_ms")] double CpuMs,
    [property: JsonPropertyName("duration_ms")] double DurationMs,
    [property: JsonPropertyName("read_pages")] double ReadPages);

public sealed record AnalysisLinksResponse(
    [property: JsonPropertyName("self")] string Self,
    [property: JsonPropertyName("queries")] string Queries,
    [property: JsonPropertyName("findings")] string Findings);

public sealed record QueryLinksResponse(
    [property: JsonPropertyName("self")] string Self,
    [property: JsonPropertyName("history")] string History,
    [property: JsonPropertyName("finding")] string Finding);

public sealed record FindingLinksResponse(
    [property: JsonPropertyName("self")] string Self,
    [property: JsonPropertyName("evidence")] string Evidence,
    [property: JsonPropertyName("recommendation")] string Recommendation);

public sealed record AnalysisCoverageResponse(
    [property: JsonPropertyName("window_complete")] bool WindowComplete,
    [property: JsonPropertyName("input_format")] string InputFormat,
    [property: JsonPropertyName("query_count")] int QueryCount,
    [property: JsonPropertyName("interval_count")] int IntervalCount,
    [property: JsonPropertyName("diagnostic_case_count")] int DiagnosticCaseCount,
    [property: JsonPropertyName("wait_capture_available")] bool WaitCaptureAvailable);

public sealed record FindingCoverageResponse(
    [property: JsonPropertyName("window_complete")] bool WindowComplete,
    [property: JsonPropertyName("input_format")] string InputFormat,
    [property: JsonPropertyName("query_count")] int QueryCount,
    [property: JsonPropertyName("finding_count")] int FindingCount,
    [property: JsonPropertyName("diagnostic_case_count")] int DiagnosticCaseCount);

public sealed record AnalysisTotalsResponse(
    [property: JsonPropertyName("regular")] MetricsResponse Regular);

public sealed record RankedQueryResponse(
    [property: JsonPropertyName("rank")] int Rank,
    [property: JsonPropertyName("query_id")] long QueryId,
    [property: JsonPropertyName("exposure_points")] double? ExposurePoints,
    [property: JsonPropertyName("mean_duration_ms")] double? MeanDurationMs,
    [property: JsonPropertyName("regular")] MetricsResponse Regular,
    [property: JsonPropertyName("plan_ids")] IReadOnlyList<long> PlanIds,
    [property: JsonPropertyName("regular_interval_ids")] IReadOnlyList<long> RegularIntervalIds,
    [property: JsonPropertyName("wait_capture_available")] bool WaitCaptureAvailable,
    [property: JsonPropertyName("wait_milliseconds")] IReadOnlyDictionary<string, double>? WaitMilliseconds,
    [property: JsonPropertyName("finding_id")] string FindingId,
    [property: JsonPropertyName("detail_url")] string DetailUrl,
    [property: JsonPropertyName("history_url")] string HistoryUrl,
    [property: JsonPropertyName("finding_url")] string FindingUrl);

public sealed record AnalysisSummaryResponse(
    [property: JsonPropertyName("synthetic")] bool Synthetic,
    [property: JsonPropertyName("analysis_id")] string AnalysisId,
    [property: JsonPropertyName("db_epoch")] string DbEpoch,
    [property: JsonPropertyName("window")] WindowResponse Window,
    [property: JsonPropertyName("coverage")] AnalysisCoverageResponse Coverage,
    [property: JsonPropertyName("totals")] AnalysisTotalsResponse Totals,
    [property: JsonPropertyName("queries")] IReadOnlyList<RankedQueryResponse> Queries,
    [property: JsonPropertyName("links")] AnalysisLinksResponse Links);

public sealed record RankedQueriesResponse(
    [property: JsonPropertyName("synthetic")] bool Synthetic,
    [property: JsonPropertyName("analysis_id")] string AnalysisId,
    [property: JsonPropertyName("db_epoch")] string DbEpoch,
    [property: JsonPropertyName("window")] WindowResponse Window,
    [property: JsonPropertyName("queries")] IReadOnlyList<RankedQueryResponse> Queries);

public sealed record ExecutionTypeMetricsResponse(
    [property: JsonPropertyName("execution_type")] int ExecutionType,
    [property: JsonPropertyName("metrics")] MetricsResponse Metrics);

public sealed record QueryDetailResponse(
    [property: JsonPropertyName("synthetic")] bool Synthetic,
    [property: JsonPropertyName("analysis_id")] string AnalysisId,
    [property: JsonPropertyName("db_epoch")] string DbEpoch,
    [property: JsonPropertyName("window")] WindowResponse Window,
    [property: JsonPropertyName("query_id")] long QueryId,
    [property: JsonPropertyName("rank")] int Rank,
    [property: JsonPropertyName("exposure_points")] double? ExposurePoints,
    [property: JsonPropertyName("mean_duration_ms")] double? MeanDurationMs,
    [property: JsonPropertyName("regular")] MetricsResponse Regular,
    [property: JsonPropertyName("execution_types")] IReadOnlyList<ExecutionTypeMetricsResponse> ExecutionTypes,
    [property: JsonPropertyName("plan_ids")] IReadOnlyList<long> PlanIds,
    [property: JsonPropertyName("regular_interval_ids")] IReadOnlyList<long> RegularIntervalIds,
    [property: JsonPropertyName("wait_capture_available")] bool WaitCaptureAvailable,
    [property: JsonPropertyName("wait_milliseconds")] IReadOnlyDictionary<string, double>? WaitMilliseconds,
    [property: JsonPropertyName("links")] QueryLinksResponse Links);

public sealed record HistoryExecutionResponse(
    [property: JsonPropertyName("execution_type")] int ExecutionType,
    [property: JsonPropertyName("metrics")] MetricsResponse Metrics,
    [property: JsonPropertyName("wait_capture_available")] bool WaitCaptureAvailable,
    [property: JsonPropertyName("wait_milliseconds")] IReadOnlyDictionary<string, double>? WaitMilliseconds);

public sealed record IntervalHistoryResponse(
    [property: JsonPropertyName("interval_id")] long IntervalId,
    [property: JsonPropertyName("executions")] IReadOnlyList<HistoryExecutionResponse> Executions);

public sealed record QueryHistoryResponse(
    [property: JsonPropertyName("synthetic")] bool Synthetic,
    [property: JsonPropertyName("db_epoch")] string DbEpoch,
    [property: JsonPropertyName("window")] WindowResponse Window,
    [property: JsonPropertyName("query_id")] long QueryId,
    [property: JsonPropertyName("intervals")] IReadOnlyList<IntervalHistoryResponse> Intervals,
    [property: JsonPropertyName("regular")] MetricsResponse Regular,
    [property: JsonPropertyName("execution_types")] IReadOnlyList<ExecutionTypeMetricsResponse> ExecutionTypes,
    [property: JsonPropertyName("wait_capture_available")] bool WaitCaptureAvailable,
    [property: JsonPropertyName("wait_milliseconds")] IReadOnlyDictionary<string, double>? WaitMilliseconds);

public sealed record FindingRowResponse(
    [property: JsonPropertyName("finding_id")] string FindingId,
    [property: JsonPropertyName("query_id")] long QueryId,
    [property: JsonPropertyName("plan_ids")] IReadOnlyList<long> PlanIds,
    [property: JsonPropertyName("exposure_points")] double? ExposurePoints,
    [property: JsonPropertyName("grade")] string Grade,
    [property: JsonPropertyName("review_status")] string ReviewStatus,
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("synthetic")] bool Synthetic,
    [property: JsonPropertyName("can_execute")] bool CanExecute,
    [property: JsonPropertyName("detail_url")] string DetailUrl,
    [property: JsonPropertyName("evidence_url")] string EvidenceUrl,
    [property: JsonPropertyName("recommendation_url")] string RecommendationUrl);

public sealed record FindingsResponse(
    [property: JsonPropertyName("synthetic")] bool Synthetic,
    [property: JsonPropertyName("analysis_id")] string AnalysisId,
    [property: JsonPropertyName("db_epoch")] string DbEpoch,
    [property: JsonPropertyName("window")] WindowResponse Window,
    [property: JsonPropertyName("coverage")] FindingCoverageResponse Coverage,
    [property: JsonPropertyName("findings")] IReadOnlyList<FindingRowResponse> Findings);

public sealed record ReasoningStepResponse(
    [property: JsonPropertyName("rule_id")] string RuleId,
    [property: JsonPropertyName("statement")] string Statement,
    [property: JsonPropertyName("evidence_ids")] IReadOnlyList<string> EvidenceIds);

public sealed record FindingEvidenceResponse(
    [property: JsonPropertyName("synthetic")] bool Synthetic,
    [property: JsonPropertyName("finding_id")] string FindingId,
    [property: JsonPropertyName("query_id")] long QueryId,
    [property: JsonPropertyName("evidence")] IReadOnlyList<FindingEvidence> Evidence,
    [property: JsonPropertyName("reasoning")] IReadOnlyList<ReasoningStepResponse> Reasoning,
    [property: JsonPropertyName("limitations")] IReadOnlyList<string> Limitations,
    [property: JsonPropertyName("can_execute")] bool CanExecute);

public sealed record ProposedActionResponse(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("requires_lab")] bool RequiresLab,
    [property: JsonPropertyName("can_execute")] bool CanExecute,
    [property: JsonPropertyName("evidence_ids")] IReadOnlyList<string> EvidenceIds);

public sealed record WithheldActionResponse(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("evidence_ids")] IReadOnlyList<string> EvidenceIds,
    [property: JsonPropertyName("can_execute")] bool CanExecute);

public sealed record RewriteResponse(
    [property: JsonPropertyName("column_id")] int ColumnId,
    [property: JsonPropertyName("column_name")] string? ColumnName,
    [property: JsonPropertyName("start_parameter_name")] string StartParameterName,
    [property: JsonPropertyName("end_parameter_name")] string EndParameterName,
    [property: JsonPropertyName("parameter_sql_type")] string ParameterSqlType,
    [property: JsonPropertyName("start_utc")] string? StartUtc,
    [property: JsonPropertyName("end_utc")] string? EndUtc,
    [property: JsonPropertyName("minimum_year")] int MinimumYear,
    [property: JsonPropertyName("maximum_year")] int MaximumYear,
    [property: JsonPropertyName("predicate_text")] string PredicateText,
    [property: JsonPropertyName("application_binding")] string ApplicationBinding,
    [property: JsonPropertyName("semantics")] IReadOnlyList<string> Semantics,
    [property: JsonPropertyName("can_execute")] bool CanExecute);

public sealed record IndexCandidateResponse(
    [property: JsonPropertyName("keys")] IReadOnlyList<int> Keys,
    [property: JsonPropertyName("includes")] IReadOnlyList<int> Includes,
    [property: JsonPropertyName("filtered")] bool Filtered,
    [property: JsonPropertyName("unique")] bool Unique,
    [property: JsonPropertyName("can_execute")] bool CanExecute);

public sealed record ExistingIndexAnalysisResponse(
    [property: JsonPropertyName("ordinal")] int Ordinal,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("keys")] IReadOnlyList<int> Keys,
    [property: JsonPropertyName("includes")] IReadOnlyList<int> Includes,
    [property: JsonPropertyName("enabled")] bool? Enabled,
    [property: JsonPropertyName("filtered")] bool? Filtered,
    [property: JsonPropertyName("hypothetical")] bool? Hypothetical,
    [property: JsonPropertyName("unique")] bool? Unique,
    [property: JsonPropertyName("primary_key")] bool? PrimaryKey,
    [property: JsonPropertyName("is_clustered")] bool? IsClustered,
    [property: JsonPropertyName("metadata_complete")] bool MetadataComplete,
    [property: JsonPropertyName("implicit_clustered_key_columns")] IReadOnlyList<int> ImplicitClusteredKeyColumns,
    [property: JsonPropertyName("leaf_coverage")] IReadOnlyList<int> LeafCoverage,
    [property: JsonPropertyName("missing_projection_columns")] IReadOnlyList<int> MissingProjectionColumns,
    [property: JsonPropertyName("has_required_key_order")] bool HasRequiredKeyOrder,
    [property: JsonPropertyName("is_usable")] bool IsUsable,
    [property: JsonPropertyName("supports_rewrite")] bool SupportsRewrite,
    [property: JsonPropertyName("rejection_reasons")] IReadOnlyList<string> RejectionReasons);

public sealed record IndexAnalysisResponse(
    [property: JsonPropertyName("equality_column")] int EqualityColumn,
    [property: JsonPropertyName("range_column")] int RangeColumn,
    [property: JsonPropertyName("projection")] IReadOnlyList<int> Projection,
    [property: JsonPropertyName("clustered_key")] IReadOnlyList<int> ClusteredKey,
    [property: JsonPropertyName("has_covering_support")] bool HasCoveringSupport,
    [property: JsonPropertyName("has_incomplete_index_metadata")] bool HasIncompleteIndexMetadata,
    [property: JsonPropertyName("indexes")] IReadOnlyList<ExistingIndexAnalysisResponse> Indexes,
    [property: JsonPropertyName("supporting_indexes")] IReadOnlyList<ExistingIndexAnalysisResponse> SupportingIndexes,
    [property: JsonPropertyName("usable_prefix_indexes")] IReadOnlyList<ExistingIndexAnalysisResponse> UsablePrefixIndexes);

public sealed record ValidationResponse(
    [property: JsonPropertyName("proposed_test")] string ProposedTest,
    [property: JsonPropertyName("steps")] IReadOnlyList<string> Steps);

public sealed record FindingRecommendationResponse(
    [property: JsonPropertyName("synthetic")] bool Synthetic,
    [property: JsonPropertyName("finding_id")] string FindingId,
    [property: JsonPropertyName("query_id")] long QueryId,
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("confidence")] string Confidence,
    [property: JsonPropertyName("can_execute")] bool CanExecute,
    [property: JsonPropertyName("reason_to_abstain")] string ReasonToAbstain,
    [property: JsonPropertyName("proposed_test")] string ProposedTest,
    [property: JsonPropertyName("alternative")] string Alternative,
    [property: JsonPropertyName("risk")] string Risk,
    [property: JsonPropertyName("proposed_actions")] IReadOnlyList<ProposedActionResponse> ProposedActions,
    [property: JsonPropertyName("withheld_actions")] IReadOnlyList<WithheldActionResponse> WithheldActions,
    [property: JsonPropertyName("rewrite")] RewriteResponse? Rewrite,
    [property: JsonPropertyName("index_candidates")] IReadOnlyList<IndexCandidateResponse> IndexCandidates,
    [property: JsonPropertyName("index_analysis")] IndexAnalysisResponse? IndexAnalysis,
    [property: JsonPropertyName("validation")] ValidationResponse Validation);
