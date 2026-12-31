export interface HealthResponse {
  status: string;
  service: string;
}

export interface WindowInfo {
  start_utc: string;
  end_utc: string;
  complete: boolean;
}

export interface Metrics {
  calls: number;
  cpu_ms: number;
  duration_ms: number;
  read_pages: number;
}

export interface AnalysisCoverage {
  window_complete: boolean;
  input_format: string;
  query_count: number;
  interval_count: number;
  diagnostic_case_count: number;
  wait_capture_available: boolean;
}

export interface RankedQuery {
  rank: number;
  query_id: number;
  exposure_points: number | null;
  mean_duration_ms: number | null;
  regular: Metrics;
  plan_ids: number[];
  regular_interval_ids: number[];
  wait_capture_available: boolean;
  wait_milliseconds: Record<string, number> | null;
  finding_id: string;
  detail_url: string;
  history_url: string;
  finding_url: string;
}

export interface AnalysisSummary {
  synthetic: boolean;
  analysis_id: string;
  db_epoch: string;
  window: WindowInfo;
  coverage: AnalysisCoverage;
  totals: {
    regular: Metrics;
  };
  queries: RankedQuery[];
  links: {
    self: string;
    queries: string;
    findings: string;
  };
}

export interface FindingRow {
  finding_id: string;
  query_id: number;
  plan_ids: number[];
  exposure_points: number | null;
  grade: string;
  review_status: string;
  action: string;
  synthetic: boolean;
  can_execute: boolean;
  detail_url: string;
  evidence_url: string;
  recommendation_url: string;
}

export interface FindingsResponse {
  synthetic: boolean;
  analysis_id: string;
  db_epoch: string;
  window: WindowInfo;
  coverage: {
    window_complete: boolean;
    input_format: string;
    query_count: number;
    finding_count: number;
    diagnostic_case_count: number;
  };
  findings: FindingRow[];
}

export interface ExecutionTypeMetrics {
  execution_type: number;
  metrics: Metrics;
}

export interface QueryDetail {
  synthetic: boolean;
  analysis_id: string;
  db_epoch: string;
  window: WindowInfo;
  query_id: number;
  rank: number;
  exposure_points: number | null;
  mean_duration_ms: number | null;
  regular: Metrics;
  execution_types: ExecutionTypeMetrics[];
  plan_ids: number[];
  regular_interval_ids: number[];
  wait_capture_available: boolean;
  wait_milliseconds: Record<string, number> | null;
  links: {
    self: string;
    history: string;
    finding: string;
  };
}

export interface HistoryExecution {
  execution_type: number;
  metrics: Metrics;
  wait_capture_available: boolean;
  wait_milliseconds: Record<string, number> | null;
}

export interface IntervalHistory {
  interval_id: number;
  executions: HistoryExecution[];
}

export interface QueryHistory {
  synthetic: boolean;
  db_epoch: string;
  window: WindowInfo;
  query_id: number;
  intervals: IntervalHistory[];
  regular: Metrics;
  execution_types: ExecutionTypeMetrics[];
  wait_capture_available: boolean;
  wait_milliseconds: Record<string, number> | null;
}

export interface FindingEvidence {
  id: string;
  kind: string;
  source: string;
  statement: string;
}

export interface FindingRule {
  id: string;
  version: string;
}

export interface FindingRecord {
  schema_version: number;
  synthetic: boolean;
  finding_id: string;
  db_epoch: string;
  window: WindowInfo;
  rules: FindingRule[];
  query_id: number;
  plan_ids: number[];
  evidence: FindingEvidence[];
  exposure_points: number | null;
  grade: string;
  review_status: string;
  proposed_test: string;
  reason_to_abstain: string;
  alternative: string;
  risk: string;
  validation: string[];
  outcome_id: string | null;
  can_execute: boolean;
}

export interface ReasoningStep {
  rule_id: string;
  statement: string;
  evidence_ids: string[];
}

export interface FindingEvidenceResponse {
  synthetic: boolean;
  finding_id: string;
  query_id: number;
  evidence: FindingEvidence[];
  reasoning: ReasoningStep[];
  limitations: string[];
  can_execute: boolean;
}

export interface ProposedAction {
  kind: string;
  description: string;
  requires_lab: boolean;
  can_execute: boolean;
  evidence_ids: string[];
}

export interface WithheldAction {
  kind: string;
  description: string;
  reason: string;
  evidence_ids: string[];
  can_execute: boolean;
}

export interface Rewrite {
  column_id: number;
  column_name: string | null;
  start_parameter_name: string;
  end_parameter_name: string;
  parameter_sql_type: string;
  start_utc: string | null;
  end_utc: string | null;
  minimum_year: number;
  maximum_year: number;
  predicate_text: string;
  application_binding: string;
  semantics: string[];
  can_execute: boolean;
}

export interface IndexCandidate {
  keys: number[];
  includes: number[];
  filtered: boolean;
  unique: boolean;
  can_execute: boolean;
}

export interface ExistingIndexAnalysis {
  ordinal: number;
  name: string | null;
  keys: number[];
  includes: number[];
  enabled: boolean | null;
  filtered: boolean | null;
  hypothetical: boolean | null;
  unique: boolean | null;
  primary_key: boolean | null;
  is_clustered: boolean | null;
  metadata_complete: boolean;
  implicit_clustered_key_columns: number[];
  leaf_coverage: number[];
  missing_projection_columns: number[];
  has_required_key_order: boolean;
  is_usable: boolean;
  supports_rewrite: boolean;
  rejection_reasons: string[];
}

export interface IndexAnalysis {
  equality_column: number;
  range_column: number;
  projection: number[];
  clustered_key: number[];
  has_covering_support: boolean;
  has_incomplete_index_metadata: boolean;
  indexes: ExistingIndexAnalysis[];
  supporting_indexes: ExistingIndexAnalysis[];
  usable_prefix_indexes: ExistingIndexAnalysis[];
}

export interface Validation {
  proposed_test: string;
  steps: string[];
}

export interface FindingRecommendation {
  synthetic: boolean;
  finding_id: string;
  query_id: number;
  action: string;
  confidence: string;
  can_execute: boolean;
  reason_to_abstain: string;
  proposed_test: string;
  alternative: string;
  risk: string;
  proposed_actions: ProposedAction[];
  withheld_actions: WithheldAction[];
  rewrite: Rewrite | null;
  index_candidates: IndexCandidate[];
  index_analysis: IndexAnalysis | null;
  validation: Validation;
}
