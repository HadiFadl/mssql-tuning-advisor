import { useMemo, useState } from 'react';
import type {
  FindingEvidence,
  FindingEvidenceResponse,
  FindingRecord,
  FindingRecommendation,
  QueryDetail,
  QueryHistory,
} from '../api/types';
import { ChevronLeftIcon } from '../components/Icons';
import { MetricCard } from '../components/MetricCard';
import { InlineError } from '../components/StatePanel';
import {
  StatusBadge,
  actionTone,
  confidenceTone,
  evidenceTone,
  gradeTone,
} from '../components/StatusBadge';
import { Link } from '../router';
import {
  actionLabel,
  confidenceLabel,
  evidenceKindLabel,
  executionTypeDescription,
  executionTypeLabel,
  formatDurationMs,
  formatExactMs,
  formatExposure,
  formatInteger,
  formatLogicalReads,
  formatReadPagesExact,
  formatUtcTimestamp,
  formatWaits,
  gradeLabel,
} from '../lib/format';
import type { QueryCaseData } from './QueryDetailPage';
import { IndexAnalysisSection } from './IndexAnalysisSection';
import { QueryPredicateSection } from './QueryPredicateSection';

function ExecutionCategoriesCard({ detail }: { detail: QueryDetail }) {
  const executionTypes = [...detail.execution_types].sort(
    (left, right) => left.execution_type - right.execution_type,
  );

  return (
    <article className="card" data-testid="execution-categories-card">
      <div className="card-heading-row">
        <h3>Execution categories</h3>
        <span className="muted">Regular ranking population kept separate</span>
      </div>
      {executionTypes.length === 0 ? (
        <p className="muted">No execution category totals were supplied.</p>
      ) : (
        <div className="table-wrapper">
          <table className="data-table data-table--compact">
            <caption className="sr-only">
              Execution metrics split by regular, aborted and failed categories
            </caption>
            <thead>
              <tr>
                <th scope="col">Category</th>
                <th scope="col" className="numeric">
                  Executions
                </th>
                <th scope="col" className="numeric">
                  CPU
                </th>
                <th scope="col" className="numeric">
                  Duration
                </th>
                <th scope="col" className="numeric">
                  Reads
                </th>
              </tr>
            </thead>
            <tbody>
              {executionTypes.map((entry) => (
                <tr key={entry.execution_type}>
                  <td>
                    <StatusBadge
                      tone={
                        entry.execution_type === 0
                          ? 'success'
                          : entry.execution_type === 3
                            ? 'warning'
                            : 'danger'
                      }
                      title={executionTypeDescription(entry.execution_type)}
                    >
                      {executionTypeLabel(entry.execution_type)}
                    </StatusBadge>
                    <div className="cell-subtext">execution_type {entry.execution_type}</div>
                  </td>
                  <td className="numeric">{formatInteger(entry.metrics.calls)}</td>
                  <td className="numeric">{formatDurationMs(entry.metrics.cpu_ms)}</td>
                  <td className="numeric">{formatDurationMs(entry.metrics.duration_ms)}</td>
                  <td className="numeric">{formatLogicalReads(entry.metrics.read_pages)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <p className="card-footnote">
        Ranking totals include regular executions only. Aborted and failed executions remain visible
        separately and are never added to exposure scores.
      </p>
    </article>
  );
}

function WaitCard({ detail }: { detail: QueryDetail }) {
  const waits = detail.wait_milliseconds;
  const entries =
    detail.wait_capture_available && waits
      ? Object.entries(waits).sort(([left], [right]) => left.localeCompare(right))
      : [];

  return (
    <article className="card" data-testid="wait-card">
      <div className="card-heading-row">
        <h3>Wait information</h3>
        <StatusBadge tone={detail.wait_capture_available ? 'success' : 'warning'}>
          {detail.wait_capture_available ? 'Wait capture available' : 'Wait capture unavailable'}
        </StatusBadge>
      </div>
      {!detail.wait_capture_available || waits === null ? (
        <p className="unavailable-note">
          Unavailable. Missing waits are reported as unavailable, never as zero-filled data.
        </p>
      ) : entries.length === 0 ? (
        <p className="muted">No wait categories were captured for regular calls.</p>
      ) : (
        <table className="data-table data-table--compact">
          <caption className="sr-only">Aggregated wait categories for regular executions</caption>
          <thead>
            <tr>
              <th scope="col">Wait category</th>
              <th scope="col" className="numeric">
                Total wait
              </th>
            </tr>
          </thead>
          <tbody>
            {entries.map(([category, milliseconds]) => (
              <tr key={category}>
                <td>{category}</td>
                <td className="numeric">{formatExactMs(milliseconds)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <p className="card-footnote">
        Wait categories are aggregated separately and never multiplied into runtime totals.
      </p>
    </article>
  );
}

function HistoryCard({
  detail,
  history,
  historyError,
}: {
  detail: QueryDetail;
  history: QueryHistory | null;
  historyError: string | null;
}) {
  const rows = useMemo(() => {
    if (!history) {
      return [];
    }

    return history.intervals.flatMap((interval) =>
      interval.executions.map((execution) => ({
        intervalId: interval.interval_id,
        execution,
      })),
    );
  }, [history]);

  return (
    <article className="card" data-testid="history-card">
      <div className="card-heading-row">
        <h3>Plans & interval history</h3>
        <span className="muted">
          {formatUtcTimestamp(detail.window.start_utc)} → {formatUtcTimestamp(detail.window.end_utc)}
        </span>
      </div>
      <div className="chip-section">
        <div>
          <span className="chip-section__label">Plan identifiers</span>
          {detail.plan_ids.length > 0 ? (
            <span className="token-row">
              {detail.plan_ids.map((planId) => (
                <span className="column-token" key={planId}>
                  Plan {planId}
                </span>
              ))}
            </span>
          ) : (
            <span className="muted">Unavailable</span>
          )}
        </div>
        <div>
          <span className="chip-section__label">Regular intervals</span>
          {detail.regular_interval_ids.length > 0 ? (
            <span className="token-row">
              {detail.regular_interval_ids.map((intervalId) => (
                <span className="column-token" key={intervalId}>
                  Interval {intervalId}
                </span>
              ))}
            </span>
          ) : (
            <span className="muted">Unavailable</span>
          )}
        </div>
      </div>

      {historyError ? (
        <InlineError
          title="Interval history unavailable"
          message={`Per-interval costs could not be loaded (${historyError}).`}
        />
      ) : rows.length === 0 ? (
        <p className="muted">No interval history rows are available.</p>
      ) : (
        <div className="table-wrapper">
          <table className="data-table data-table--compact">
            <caption className="sr-only">
              Per-interval costs and wait categories separated by execution type
            </caption>
            <thead>
              <tr>
                <th scope="col">Interval</th>
                <th scope="col">Execution type</th>
                <th scope="col" className="numeric">
                  Executions
                </th>
                <th scope="col" className="numeric">
                  CPU
                </th>
                <th scope="col" className="numeric">
                  Duration
                </th>
                <th scope="col" className="numeric">
                  Reads
                </th>
                <th scope="col">Waits</th>
              </tr>
            </thead>
            <tbody>
              {rows.map(({ intervalId, execution }) => (
                <tr key={`${intervalId}-${execution.execution_type}`}>
                  <td className="numeric">{intervalId}</td>
                  <td>
                    <StatusBadge
                      tone={
                        execution.execution_type === 0
                          ? 'success'
                          : execution.execution_type === 3
                            ? 'warning'
                            : 'danger'
                      }
                    >
                      {executionTypeLabel(execution.execution_type)}
                    </StatusBadge>
                  </td>
                  <td className="numeric">{formatInteger(execution.metrics.calls)}</td>
                  <td className="numeric">{formatExactMs(execution.metrics.cpu_ms)}</td>
                  <td className="numeric">{formatExactMs(execution.metrics.duration_ms)}</td>
                  <td className="numeric">{formatReadPagesExact(execution.metrics.read_pages)}</td>
                  <td>{formatWaits(execution.wait_milliseconds, execution.wait_capture_available)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </article>
  );
}

function EvidenceCard({ item }: { item: FindingEvidence }) {
  return (
    <article className="evidence-card" data-testid={`evidence-${item.id}`}>
      <div className="evidence-card__header">
        <div className="badge-stack badge-stack--inline">
          <span className="evidence-id">{item.id}</span>
          <StatusBadge tone={evidenceTone(item.kind)}>{evidenceKindLabel(item.kind)}</StatusBadge>
        </div>
        <span className="muted">Source: {item.source}</span>
      </div>
      <p>{item.statement}</p>
    </article>
  );
}

function DiagnosticSection({
  findingRecord,
  findingError,
  evidence,
  evidenceError,
}: {
  findingRecord: FindingRecord | null;
  findingError: string | null;
  evidence: FindingEvidenceResponse | null;
  evidenceError: string | null;
}) {
  const evidenceItems = evidence?.evidence ?? findingRecord?.evidence ?? [];

  return (
    <section aria-labelledby="diagnostic-heading" className="section">
      <div className="section-heading">
        <h2 id="diagnostic-heading">Diagnostic findings & evidence</h2>
        {findingRecord ? (
          <div className="badge-stack badge-stack--inline">
            <StatusBadge tone={gradeTone(findingRecord.grade)}>
              {gradeLabel(findingRecord.grade)}
            </StatusBadge>
            <StatusBadge tone="neutral">Review: {findingRecord.review_status}</StatusBadge>
          </div>
        ) : null}
      </div>

      {findingError ? (
        <InlineError
          title="Finding record unavailable"
          message={`The finding record could not be loaded (${findingError}).`}
        />
      ) : null}

      {findingRecord ? (
        <article className="card">
          <div className="card-heading-row">
            <h3>Finding summary</h3>
            <span className="muted mono">{findingRecord.finding_id}</span>
          </div>
          <div className="rules-row">
            <span className="chip-section__label">Rules applied</span>
            {findingRecord.rules.map((rule) => (
              <StatusBadge key={rule.id} tone="info">
                {rule.id} v{rule.version}
              </StatusBadge>
            ))}
            <span className="muted">Finding schema v{findingRecord.schema_version}</span>
          </div>
          <dl className="summary-grid">
            <div>
              <dt>Reason to abstain / withhold</dt>
              <dd>{findingRecord.reason_to_abstain}</dd>
            </div>
            <div>
              <dt>Proposed test</dt>
              <dd>{findingRecord.proposed_test}</dd>
            </div>
            <div>
              <dt>Alternative</dt>
              <dd>{findingRecord.alternative}</dd>
            </div>
            <div>
              <dt>Risk</dt>
              <dd>{findingRecord.risk}</dd>
            </div>
          </dl>
        </article>
      ) : null}

      {evidenceError ? (
        <InlineError
          title="Reasoning and limitations unavailable"
          message={`Detailed evidence metadata could not be loaded (${evidenceError}).`}
        />
      ) : null}

      {evidenceItems.length > 0 ? (
        <div className="evidence-list">
          {evidenceItems.map((item) => (
            <EvidenceCard key={item.id} item={item} />
          ))}
        </div>
      ) : (
        <article className="card card--muted">
          <h3>No evidence items available</h3>
          <p>Missing evidence is reported as unavailable rather than inferred.</p>
        </article>
      )}

      {evidence && evidence.reasoning.length > 0 ? (
        <article className="card">
          <h3>Reasoning chain</h3>
          <ol className="reasoning-list">
            {evidence.reasoning.map((step, index) => (
              <li key={`${step.rule_id}-${index}`}>
                <StatusBadge tone="info">{step.rule_id}</StatusBadge>
                <p>{step.statement}</p>
                <span className="muted">Evidence: {step.evidence_ids.join(', ')}</span>
              </li>
            ))}
          </ol>
        </article>
      ) : null}

      {evidence && evidence.limitations.length > 0 ? (
        <article className="card">
          <h3>Limitations & confidence boundaries</h3>
          <ul className="limitations-list">
            {evidence.limitations.map((limitation) => (
              <li key={limitation}>{limitation}</li>
            ))}
          </ul>
        </article>
      ) : null}
    </section>
  );
}

function ValidationChecklist({ steps }: { steps: string[] }) {
  const [checked, setChecked] = useState<Set<number>>(new Set());

  const toggle = (index: number) => {
    setChecked((current) => {
      const next = new Set(current);
      if (next.has(index)) {
        next.delete(index);
      } else {
        next.add(index);
      }
      return next;
    });
  };

  return (
    <fieldset className="checklist" data-testid="validation-checklist">
      <legend>Validation checklist for DBA review</legend>
      <p className="muted">
        {checked.size} of {steps.length} reviewed locally. Checklist state is not saved and no action
        is executed.
      </p>
      <div className="checklist-items">
        {steps.map((step, index) => (
          <label key={step} className="checklist-item">
            <input
              type="checkbox"
              checked={checked.has(index)}
              onChange={() => toggle(index)}
            />
            <span>{step}</span>
          </label>
        ))}
      </div>
    </fieldset>
  );
}

function RecommendationSection({
  recommendation,
  recommendationError,
}: {
  recommendation: FindingRecommendation | null;
  recommendationError: string | null;
}) {
  if (recommendationError) {
    return (
      <section aria-labelledby="recommendation-heading" className="section">
        <div className="section-heading">
          <h2 id="recommendation-heading">Recommendation & validation</h2>
        </div>
        <InlineError
          title="Recommendation unavailable"
          message={`The advisory recommendation could not be loaded (${recommendationError}).`}
        />
      </section>
    );
  }

  if (!recommendation) {
    return null;
  }

  return (
    <section aria-labelledby="recommendation-heading" className="section">
      <div className="section-heading">
        <h2 id="recommendation-heading">Recommendation & validation</h2>
        <div className="badge-stack badge-stack--inline">
          <StatusBadge tone={actionTone(recommendation.action)}>
            {actionLabel(recommendation.action)}
          </StatusBadge>
          <StatusBadge tone={confidenceTone(recommendation.confidence)}>
            {confidenceLabel(recommendation.confidence)}
          </StatusBadge>
          <StatusBadge tone="synthetic">Advisory only · no execution</StatusBadge>
        </div>
      </div>

      <article className="card">
        <dl className="summary-grid">
          <div>
            <dt>Proposed test</dt>
            <dd>{recommendation.proposed_test}</dd>
          </div>
          <div>
            <dt>Reason to abstain</dt>
            <dd>{recommendation.reason_to_abstain}</dd>
          </div>
          <div>
            <dt>Alternative</dt>
            <dd>{recommendation.alternative}</dd>
          </div>
          <div>
            <dt>Risk</dt>
            <dd>{recommendation.risk}</dd>
          </div>
        </dl>
      </article>

      <div className="info-grid">
        <article className="card">
          <h3>Proposed actions for review</h3>
          {recommendation.proposed_actions.length === 0 ? (
            <p className="muted">No proposed actions were returned.</p>
          ) : (
            <div className="action-list">
              {recommendation.proposed_actions.map((action) => (
                <article className="action-card" key={`${action.kind}-${action.description}`}>
                  <div className="badge-stack badge-stack--inline">
                    <StatusBadge tone="info">{action.kind.replaceAll('_', ' ')}</StatusBadge>
                    {action.requires_lab ? (
                      <StatusBadge tone="warning">Lab validation required</StatusBadge>
                    ) : null}
                    <StatusBadge tone="synthetic">Advisory only</StatusBadge>
                  </div>
                  <p>{action.description}</p>
                  <span className="muted">Evidence: {action.evidence_ids.join(', ')}</span>
                </article>
              ))}
            </div>
          )}
        </article>

        <article className="card">
          <h3>Withheld actions & reasons</h3>
          {recommendation.withheld_actions.length === 0 ? (
            <p className="muted">No actions were withheld.</p>
          ) : (
            <div className="action-list">
              {recommendation.withheld_actions.map((action) => (
                <article className="action-card action-card--withheld" key={`${action.kind}-${action.description}`}>
                  <div className="badge-stack badge-stack--inline">
                    <StatusBadge tone="warning">{action.kind.replaceAll('_', ' ')}</StatusBadge>
                    <StatusBadge tone="synthetic">Not proposed</StatusBadge>
                  </div>
                  <p>
                    <strong>Withheld:</strong> {action.description}
                  </p>
                  <p>
                    <strong>Reason:</strong> {action.reason}
                  </p>
                  <span className="muted">Evidence: {action.evidence_ids.join(', ')}</span>
                </article>
              ))}
            </div>
          )}
        </article>
      </div>

      <article className="card">
        <h3>Alternatives</h3>
        <p>{recommendation.alternative}</p>
        <p className="muted">
          Alternative paths are advisory options for DBA review; no change is applied by this
          application.
        </p>
      </article>

      <ValidationChecklist steps={recommendation.validation.steps} />
    </section>
  );
}

export function QueryDetailView({ data }: { data: QueryCaseData }) {
  const { detail, history, finding, evidence, recommendation } = data;
  const findingRecord = finding.data;
  const recommendationData = recommendation.data;
  const action = recommendationData?.action ?? '';
  const isInsufficientEvidence = action === 'collect_more_evidence';

  return (
    <div className="page" data-testid="query-detail">
      <div className="detail-nav">
        <Link to="/" className="back-link">
          <ChevronLeftIcon width={16} height={16} />
          Workload dashboard
        </Link>
      </div>

      <header className="page-header page-header--detail">
        <div>
          <div className="eyebrow">
            <StatusBadge tone="synthetic">Synthetic query review</StatusBadge>
            <StatusBadge tone="neutral">Rank #{detail.rank}</StatusBadge>
            <span className="mono">{detail.db_epoch}</span>
          </div>
          <h1>Query {detail.query_id}</h1>
          <p className="page-subtitle">
            {formatUtcTimestamp(detail.window.start_utc)} → {formatUtcTimestamp(detail.window.end_utc)}{' '}
            · synthetic fixture review
          </p>
          <div className="badge-stack badge-stack--inline">
            {findingRecord ? (
              <StatusBadge tone={gradeTone(findingRecord.grade)}>
                {gradeLabel(findingRecord.grade)}
              </StatusBadge>
            ) : null}
            {action ? (
              <StatusBadge tone={actionTone(action)}>{actionLabel(action)}</StatusBadge>
            ) : null}
            {recommendationData ? (
              <StatusBadge tone={confidenceTone(recommendationData.confidence)}>
                {confidenceLabel(recommendationData.confidence)}
              </StatusBadge>
            ) : null}
            <StatusBadge tone="synthetic">No execution capability</StatusBadge>
          </div>
        </div>
      </header>

      {isInsufficientEvidence && recommendationData ? (
        <div className="callout callout--warning callout--prominent" role="status" data-testid="insufficient-evidence-callout">
          <strong>Diagnostic evidence is insufficient.</strong>
          <p>{recommendationData.reason_to_abstain}</p>
          <p>
            The advisor does not fabricate query rewrites, index recommendations or performance
            estimates. Exposure alone does not establish predicate shape, catalog coverage or access
            cost.
          </p>
        </div>
      ) : null}

      {finding.error ? (
        <InlineError
          title="Finding record unavailable"
          message={`The finding record could not be loaded (${finding.error.message}).`}
        />
      ) : null}
      {recommendation.error ? (
        <InlineError
          title="Recommendation unavailable"
          message={`The advisory recommendation could not be loaded (${recommendation.error.message}).`}
        />
      ) : null}

      <section aria-labelledby="execution-metrics-heading" className="section">
        <div className="section-heading">
          <h2 id="execution-metrics-heading">Execution metrics</h2>
          <span className="muted">Regular executions · observed exposure only</span>
        </div>
        <div className="metric-grid metric-grid--six">
          <MetricCard
            label="Regular executions"
            value={formatInteger(detail.regular.calls)}
            detail="Completed regular calls"
            testId="detail-executions"
          />
          <MetricCard
            label="CPU time"
            value={formatDurationMs(detail.regular.cpu_ms)}
            detail={`${formatExactMs(detail.regular.cpu_ms)} total`}
            testId="detail-cpu"
          />
          <MetricCard
            label="Total duration"
            value={formatDurationMs(detail.regular.duration_ms)}
            detail={`${formatExactMs(detail.regular.duration_ms)} total`}
            testId="detail-duration"
          />
          <MetricCard
            label="Logical reads"
            value={formatLogicalReads(detail.regular.read_pages)}
            unit="logical reads"
            detail={`${formatReadPagesExact(detail.regular.read_pages)} total`}
            testId="detail-reads"
          />
          <MetricCard
            label="Mean duration"
            value={
              detail.mean_duration_ms === null
                ? 'Unavailable'
                : formatDurationMs(detail.mean_duration_ms)
            }
            detail="Mean per regular execution"
            testId="detail-mean-duration"
          />
          <MetricCard
            label="Exposure score"
            value={formatExposure(detail.exposure_points)}
            unit={detail.exposure_points === null ? undefined : 'points'}
            detail="Observed exposure — not predicted savings"
            tone="accent"
            testId="detail-exposure"
          />
        </div>
        <p className="section-note">
          Exposure points rank observed workload within the window. They are not a predicted
          performance improvement and no measured savings are claimed.
        </p>
      </section>

      <section aria-labelledby="runtime-breakdown-heading" className="section">
        <div className="section-heading">
          <h2 id="runtime-breakdown-heading">Runtime breakdown & waits</h2>
        </div>
        <div className="info-grid info-grid--two">
          <ExecutionCategoriesCard detail={detail} />
          <WaitCard detail={detail} />
        </div>
      </section>

      <section aria-labelledby="plans-history-heading" className="section">
        <div className="section-heading">
          <h2 id="plans-history-heading">Plan & interval evidence</h2>
        </div>
        <HistoryCard
          detail={detail}
          history={history.data}
          historyError={history.error?.message ?? null}
        />
      </section>

      <QueryPredicateSection
        findingRecord={findingRecord}
        evidence={evidence.data}
        recommendation={recommendationData}
        recommendationError={recommendation.error?.message ?? null}
      />

      <DiagnosticSection
        findingRecord={findingRecord}
        findingError={finding.error?.message ?? null}
        evidence={evidence.data}
        evidenceError={evidence.error?.message ?? null}
      />

      <RecommendationSection
        recommendation={recommendationData}
        recommendationError={recommendation.error?.message ?? null}
      />

      {recommendationData ? <IndexAnalysisSection recommendation={recommendationData} /> : null}
    </div>
  );
}
