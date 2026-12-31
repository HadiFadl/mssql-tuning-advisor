import type {
  AnalysisSummary,
  FindingEvidenceResponse,
  FindingRecommendation,
  FindingRecord,
  FindingsResponse,
  Metrics,
  QueryDetail,
  QueryHistory,
} from '../api/types';
import type { QueryCaseData } from '../pages/QueryDetailPage';

export const metricsQ42: Metrics = {
  calls: 1200,
  cpu_ms: 36000,
  duration_ms: 240000,
  read_pages: 1800000,
};

export const metricsQ77: Metrics = {
  calls: 3000,
  cpu_ms: 144000,
  duration_ms: 960000,
  read_pages: 10200000,
};

export function makeAnalysis(overrides: Partial<AnalysisSummary> = {}): AnalysisSummary {
  return {
    synthetic: true,
    analysis_id: 'demo',
    db_epoch: 'demo-1',
    window: {
      start_utc: '2026-01-05T08:00:00Z',
      end_utc: '2026-01-05T10:00:00Z',
      complete: true,
    },
    coverage: {
      window_complete: true,
      input_format: 'raw_microseconds',
      query_count: 2,
      interval_count: 2,
      diagnostic_case_count: 1,
      wait_capture_available: true,
    },
    totals: {
      regular: {
        calls: 4200,
        cpu_ms: 180000,
        duration_ms: 1200000,
        read_pages: 12000000,
      },
    },
    queries: [
      {
        rank: 1,
        query_id: 77,
        exposure_points: 81.5,
        mean_duration_ms: 320,
        regular: metricsQ77,
        plan_ids: [770],
        regular_interval_ids: [1, 2],
        wait_capture_available: false,
        wait_milliseconds: null,
        finding_id: 'demo-1-q77-1',
        detail_url: '/v1/analyses/demo/queries/77',
        history_url: '/v1/queries/77/history',
        finding_url: '/v1/findings/demo-1-q77-1',
      },
      {
        rank: 2,
        query_id: 42,
        exposure_points: 18.5,
        mean_duration_ms: 200,
        regular: metricsQ42,
        plan_ids: [420],
        regular_interval_ids: [1, 2],
        wait_capture_available: true,
        wait_milliseconds: { 'Buffer IO': 3600, Lock: 150 },
        finding_id: 'demo-1-q42-1',
        detail_url: '/v1/analyses/demo/queries/42',
        history_url: '/v1/queries/42/history',
        finding_url: '/v1/findings/demo-1-q42-1',
      },
    ],
    links: {
      self: '/v1/analyses/demo',
      queries: '/v1/analyses/demo/queries',
      findings: '/v1/analyses/demo/findings',
    },
    ...overrides,
  };
}

export function makeFindings(overrides: Partial<FindingsResponse> = {}): FindingsResponse {
  return {
    synthetic: true,
    analysis_id: 'demo',
    db_epoch: 'demo-1',
    window: {
      start_utc: '2026-01-05T08:00:00Z',
      end_utc: '2026-01-05T10:00:00Z',
      complete: true,
    },
    coverage: {
      window_complete: true,
      input_format: 'raw_microseconds',
      query_count: 2,
      finding_count: 2,
      diagnostic_case_count: 1,
    },
    findings: [
      {
        finding_id: 'demo-1-q77-1',
        query_id: 77,
        plan_ids: [770],
        exposure_points: 81.5,
        grade: 'clue',
        review_status: 'open',
        action: 'collect_more_evidence',
        synthetic: true,
        can_execute: false,
        detail_url: '/v1/findings/demo-1-q77-1',
        evidence_url: '/v1/findings/demo-1-q77-1/evidence',
        recommendation_url: '/v1/findings/demo-1-q77-1/recommendation',
      },
      {
        finding_id: 'demo-1-q42-1',
        query_id: 42,
        plan_ids: [420],
        exposure_points: 18.5,
        grade: 'corroborated',
        review_status: 'open',
        action: 'test_rewrite_suppress_covered_index',
        synthetic: true,
        can_execute: false,
        detail_url: '/v1/findings/demo-1-q42-1',
        evidence_url: '/v1/findings/demo-1-q42-1/evidence',
        recommendation_url: '/v1/findings/demo-1-q42-1/recommendation',
      },
    ],
    ...overrides,
  };
}

export function makeDetail(overrides: Partial<QueryDetail> = {}): QueryDetail {
  return {
    synthetic: true,
    analysis_id: 'demo',
    db_epoch: 'demo-1',
    window: {
      start_utc: '2026-01-05T08:00:00Z',
      end_utc: '2026-01-05T10:00:00Z',
      complete: true,
    },
    query_id: 42,
    rank: 2,
    exposure_points: 18.5,
    mean_duration_ms: 200,
    regular: metricsQ42,
    execution_types: [
      { execution_type: 0, metrics: metricsQ42 },
      {
        execution_type: 3,
        metrics: { calls: 5, cpu_ms: 10, duration_ms: 3000, read_pages: 500 },
      },
      {
        execution_type: 4,
        metrics: { calls: 1, cpu_ms: 1.2, duration_ms: 3, read_pages: 20 },
      },
    ],
    plan_ids: [420],
    regular_interval_ids: [1, 2],
    wait_capture_available: true,
    wait_milliseconds: { 'Buffer IO': 3600, Lock: 150 },
    links: {
      self: '/v1/analyses/demo/queries/42',
      history: '/v1/queries/42/history',
      finding: '/v1/findings/demo-1-q42-1',
    },
    ...overrides,
  };
}

export function makeHistory(overrides: Partial<QueryHistory> = {}): QueryHistory {
  return {
    synthetic: true,
    db_epoch: 'demo-1',
    window: {
      start_utc: '2026-01-05T08:00:00Z',
      end_utc: '2026-01-05T10:00:00Z',
      complete: true,
    },
    query_id: 42,
    intervals: [
      {
        interval_id: 1,
        executions: [
          {
            execution_type: 0,
            metrics: { calls: 600, cpu_ms: 12000, duration_ms: 90000, read_pages: 600000 },
            wait_capture_available: true,
            wait_milliseconds: { 'Buffer IO': 2000, Lock: 150 },
          },
        ],
      },
      {
        interval_id: 2,
        executions: [
          {
            execution_type: 0,
            metrics: { calls: 600, cpu_ms: 24000, duration_ms: 150000, read_pages: 1200000 },
            wait_capture_available: true,
            wait_milliseconds: { 'Buffer IO': 1600 },
          },
          {
            execution_type: 3,
            metrics: { calls: 5, cpu_ms: 10, duration_ms: 3000, read_pages: 500 },
            wait_capture_available: true,
            wait_milliseconds: { Lock: 5000 },
          },
          {
            execution_type: 4,
            metrics: { calls: 1, cpu_ms: 1.2, duration_ms: 3, read_pages: 20 },
            wait_capture_available: false,
            wait_milliseconds: null,
          },
        ],
      },
    ],
    regular: metricsQ42,
    execution_types: [
      { execution_type: 0, metrics: metricsQ42 },
      {
        execution_type: 3,
        metrics: { calls: 5, cpu_ms: 10, duration_ms: 3000, read_pages: 500 },
      },
      {
        execution_type: 4,
        metrics: { calls: 1, cpu_ms: 1.2, duration_ms: 3, read_pages: 20 },
      },
    ],
    wait_capture_available: true,
    wait_milliseconds: { 'Buffer IO': 3600, Lock: 150 },
    ...overrides,
  };
}

export function makeFindingRecord(overrides: Partial<FindingRecord> = {}): FindingRecord {
  return {
    schema_version: 1,
    synthetic: true,
    finding_id: 'demo-1-q42-1',
    db_epoch: 'demo-1',
    window: {
      start_utc: '2026-01-05T08:00:00Z',
      end_utc: '2026-01-05T10:00:00Z',
      complete: true,
    },
    rules: [
      { id: 'QRY-01', version: '0.1' },
      { id: 'IDX-02', version: '0.1' },
    ],
    query_id: 42,
    plan_ids: [420],
    evidence: [
      {
        id: 'E1',
        kind: 'observed',
        source: 'fixture runtime',
        statement: '1,200 regular calls and 1.8 million logical page reads across 2 synthetic intervals.',
      },
      {
        id: 'E2',
        kind: 'observed',
        source: 'fixture catalog',
        statement:
          'clustered key [1]. equality column 2 and range column 3. projection [1, 3, 4]. existing indexes: index 1 (nonunique) keys [2, 3], includes [4], enabled=true, filtered=false, hypothetical=false, clustered=false.',
      },
      {
        id: 'E3',
        kind: 'inferred',
        source: 'fixture predicate and compiled shape',
        statement:
          'Bound YEAR residual on UTC datetime2 column 3 with validated year domain 1..9998 is a candidate for a typed half-open UTC range.',
      },
      {
        id: 'E4',
        kind: 'unavailable',
        source: 'actual operator counters',
        statement: 'Actual rows read at this access operator have not been captured.',
      },
    ],
    exposure_points: 18.5,
    grade: 'corroborated',
    review_status: 'open',
    proposed_test: 'Test a typed half-open UTC date range on the existing index.',
    reason_to_abstain:
      'Do not propose a second covering index. The required ordered prefix and payload are present.',
    alternative: 'Investigate parameter skew if the typed range still performs poorly.',
    risk: 'Changing calendar boundaries, handling of NULL years or the upper domain can change results.',
    validation: [
      'Compare multisets, metadata and declared ordering with duplicates and NULLs.',
      'Verify boundaries and leap years across the supported input domain.',
      'Compare plans, per-call reads, CPU and write guardrails on an isolated copy.',
    ],
    outcome_id: null,
    can_execute: false,
    ...overrides,
  };
}

export function makeEvidence(overrides: Partial<FindingEvidenceResponse> = {}): FindingEvidenceResponse {
  const finding = makeFindingRecord();
  return {
    synthetic: true,
    finding_id: 'demo-1-q42-1',
    query_id: 42,
    evidence: finding.evidence,
    reasoning: [
      {
        rule_id: 'QRY-01',
        statement:
          'QRY-01 detected a bound YEAR residual on UTC datetime2 column 3 with validated year domain 1..9998; a typed half-open UTC range rewrite is available.',
        evidence_ids: ['E3'],
      },
      {
        rule_id: 'IDX-02',
        statement:
          'IDX-02 found existing index index 1 (nonunique) with ordered prefix (2, 3) and leaf coverage of projection [1, 3, 4]; a duplicate covering index is suppressed.',
        evidence_ids: ['E2'],
      },
    ],
    limitations: [
      'This bounded rule handles only the pre-bound YEAR(column) = @year UTC datetime2 pattern and does not parse arbitrary customer SQL.',
      'No measured performance improvement is claimed; synthetic workload values describe observed exposure only.',
      'A duplicate covering index was withheld; do not create it without new evidence.',
      'Actual operator counters were not captured; compiled plans alone cannot prove actual row counts.',
    ],
    can_execute: false,
    ...overrides,
  };
}

export function makeRecommendation(
  overrides: Partial<FindingRecommendation> = {},
): FindingRecommendation {
  return {
    synthetic: true,
    finding_id: 'demo-1-q42-1',
    query_id: 42,
    action: 'test_rewrite_suppress_covered_index',
    confidence: 'high',
    can_execute: false,
    reason_to_abstain:
      'Do not propose a second covering index. The required ordered prefix and payload are present.',
    proposed_test: 'Test a typed half-open UTC date range on the existing index.',
    alternative: 'Investigate parameter skew if the typed range still performs poorly.',
    risk: 'Changing calendar boundaries, handling of NULL years or the upper domain can change results.',
    proposed_actions: [
      {
        kind: 'test_rewrite',
        description: 'Test a typed half-open UTC date range on the existing index.',
        requires_lab: true,
        can_execute: false,
        evidence_ids: ['E1', 'E2', 'E3'],
      },
    ],
    withheld_actions: [
      {
        kind: 'add_covering_index',
        description: 'Creating a second covering index on the same ordered prefix and payload.',
        reason:
          'An ordinary enabled, unfiltered, non-hypothetical covering index already supplies the required prefix and leaf coverage.',
        evidence_ids: ['E2'],
        can_execute: false,
      },
    ],
    rewrite: {
      column_id: 3,
      column_name: null,
      start_parameter_name: '@startUtc',
      end_parameter_name: '@endUtc',
      parameter_sql_type: 'datetime2(0)',
      start_utc: null,
      end_utc: null,
      minimum_year: 1,
      maximum_year: 9998,
      predicate_text: 'column 3 >= @startUtc AND column 3 < @endUtc',
      application_binding:
        'Validate the requested year in 1..9998, bind @startUtc to the first instant of that UTC year and @endUtc to the first instant of the next UTC year, using the same datetime2 type as the column.',
      semantics: [
        "Half-open UTC interval: the start instant is included and the next year's first instant is excluded.",
        'Both range parameters use the same typed datetime2 scale as the indexed column; no string conversion is used.',
      ],
      can_execute: false,
    },
    index_candidates: [],
    index_analysis: {
      equality_column: 2,
      range_column: 3,
      projection: [1, 3, 4],
      clustered_key: [1],
      has_covering_support: true,
      has_incomplete_index_metadata: false,
      indexes: [
        {
          ordinal: 0,
          name: null,
          keys: [2, 3],
          includes: [4],
          enabled: true,
          filtered: false,
          hypothetical: false,
          unique: null,
          primary_key: null,
          is_clustered: false,
          metadata_complete: true,
          implicit_clustered_key_columns: [1],
          leaf_coverage: [2, 3, 4, 1],
          missing_projection_columns: [],
          has_required_key_order: true,
          is_usable: true,
          supports_rewrite: true,
          rejection_reasons: [],
        },
      ],
      supporting_indexes: [],
      usable_prefix_indexes: [],
    },
    validation: {
      proposed_test: 'Test a typed half-open UTC date range on the existing index.',
      steps: [
        'Compare multisets, metadata and declared ordering with duplicates and NULLs.',
        'Verify boundaries and leap years across the supported input domain.',
        'Compare plans, per-call reads, CPU and write guardrails on an isolated copy.',
      ],
    },
    ...overrides,
  };
}

export function makeQ42Case(overrides: Partial<QueryCaseData> = {}): QueryCaseData {
  const recommendation = makeRecommendation();
  recommendation.index_analysis = {
    ...recommendation.index_analysis!,
    supporting_indexes: [recommendation.index_analysis!.indexes[0]],
    usable_prefix_indexes: [recommendation.index_analysis!.indexes[0]],
  };
  return {
    detail: makeDetail(),
    history: { data: makeHistory(), error: null },
    finding: { data: makeFindingRecord(), error: null },
    evidence: { data: makeEvidence(), error: null },
    recommendation: { data: recommendation, error: null },
    ...overrides,
  };
}

export function makeQ77Case(): QueryCaseData {
  const finding = makeFindingRecord({
    finding_id: 'demo-1-q77-1',
    query_id: 77,
    plan_ids: [770],
    exposure_points: 81.5,
    grade: 'clue',
    proposed_test:
      'Collect the missing predicate, catalog and access-cost evidence before proposing a rewrite or index.',
    reason_to_abstain:
      'Insufficient evidence: no bound diagnostic features or catalog snapshot were supplied for query 77.',
    alternative: 'Keep no change as the default until the missing evidence is captured.',
    risk: 'Guessing date semantics, catalog coverage or access cost could produce a non-equivalent rewrite or a duplicate index.',
    validation: [
      'Capture bound predicate features, predicate column type and UTC date semantics.',
      'Capture a fresh complete catalog snapshot with ordered keys, includes and implicit clustered key.',
      'Confirm access cost from repeated regular intervals and actual operator counters.',
    ],
    evidence: [
      {
        id: 'E1',
        kind: 'observed',
        source: 'fixture runtime',
        statement: '3,000 regular calls and 10.2 million logical page reads across 2 synthetic intervals.',
      },
      {
        id: 'E2',
        kind: 'unavailable',
        source: 'fixture catalog',
        statement: 'No catalog snapshot was supplied for query 77.',
      },
      {
        id: 'E3',
        kind: 'unavailable',
        source: 'fixture predicate and compiled shape',
        statement: 'No bound predicate features were supplied for query 77.',
      },
      {
        id: 'E4',
        kind: 'unavailable',
        source: 'actual operator counters',
        statement: 'Actual rows read at this access operator have not been captured.',
      },
    ],
  });
  const evidence = makeEvidence({
    finding_id: 'demo-1-q77-1',
    query_id: 77,
    evidence: finding.evidence,
    reasoning: [
      {
        rule_id: 'QRY-01',
        statement: 'QRY-01 cannot evaluate a date predicate because no bound predicate features were supplied.',
        evidence_ids: ['E3'],
      },
      {
        rule_id: 'IDX-02',
        statement: 'IDX-02 cannot evaluate existing coverage because no catalog snapshot was supplied.',
        evidence_ids: ['E2'],
      },
    ],
    limitations: [
      'No measured performance improvement is claimed; synthetic workload values describe observed exposure only.',
      'No rewrite or index recommendation is emitted until bound predicate and catalog evidence are captured.',
    ],
  });
  const recommendation = makeRecommendation({
    finding_id: 'demo-1-q77-1',
    query_id: 77,
    action: 'collect_more_evidence',
    confidence: 'low',
    reason_to_abstain:
      'Insufficient evidence: no bound diagnostic features or catalog snapshot were supplied for query 77.',
    proposed_test:
      'Collect the missing predicate, catalog and access-cost evidence before proposing a rewrite or index.',
    alternative: 'Keep no change as the default until the missing evidence is captured.',
    risk: 'Guessing date semantics, catalog coverage or access cost could produce a non-equivalent rewrite or a duplicate index.',
    proposed_actions: [
      {
        kind: 'collect_evidence',
        description:
          'Capture bound predicate features, UTC date semantics, a fresh catalog snapshot and repeated access cost for this query.',
        requires_lab: false,
        can_execute: false,
        evidence_ids: ['E2', 'E3', 'E4'],
      },
    ],
    withheld_actions: [
      {
        kind: 'rewrite_and_index_recommendation',
        description: 'Proposing a rewrite or an index from exposure alone.',
        reason: 'Exposure does not establish the predicate shape, catalog coverage or access cost.',
        evidence_ids: ['E1', 'E2', 'E3'],
        can_execute: false,
      },
    ],
    rewrite: null,
    index_candidates: [],
    index_analysis: null,
    validation: {
      proposed_test:
        'Collect the missing predicate, catalog and access-cost evidence before proposing a rewrite or index.',
      steps: [
        'Capture bound predicate features, predicate column type and UTC date semantics.',
        'Capture a fresh complete catalog snapshot with ordered keys, includes and implicit clustered key.',
        'Confirm access cost from repeated regular intervals and actual operator counters.',
      ],
    },
  });
  return {
    detail: makeDetail({
      query_id: 77,
      rank: 1,
      exposure_points: 81.5,
      mean_duration_ms: 320,
      regular: metricsQ77,
      execution_types: [{ execution_type: 0, metrics: metricsQ77 }],
      plan_ids: [770],
      wait_capture_available: false,
      wait_milliseconds: null,
      links: {
        self: '/v1/analyses/demo/queries/77',
        history: '/v1/queries/77/history',
        finding: '/v1/findings/demo-1-q77-1',
      },
    }),
    history: {
      data: makeHistory({
        query_id: 77,
        intervals: [
          {
            interval_id: 1,
            executions: [
              {
                execution_type: 0,
                metrics: { calls: 1500, cpu_ms: 72000, duration_ms: 480000, read_pages: 5100000 },
                wait_capture_available: false,
                wait_milliseconds: null,
              },
            ],
          },
          {
            interval_id: 2,
            executions: [
              {
                execution_type: 0,
                metrics: { calls: 1500, cpu_ms: 72000, duration_ms: 480000, read_pages: 5100000 },
                wait_capture_available: false,
                wait_milliseconds: null,
              },
            ],
          },
        ],
        regular: metricsQ77,
        execution_types: [{ execution_type: 0, metrics: metricsQ77 }],
        wait_capture_available: false,
        wait_milliseconds: null,
      }),
      error: null,
    },
    finding: { data: finding, error: null },
    evidence: { data: evidence, error: null },
    recommendation: { data: recommendation, error: null },
  };
}
