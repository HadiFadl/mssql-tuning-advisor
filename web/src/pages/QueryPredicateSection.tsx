import type {
  FindingEvidenceResponse,
  FindingRecommendation,
  FindingRecord,
} from '../api/types';
import { CheckIcon, CopyIcon } from '../components/Icons';
import { InlineError } from '../components/StatePanel';
import { StatusBadge } from '../components/StatusBadge';
import { useCopyToClipboard } from '../hooks/useCopyToClipboard';
import {
  buildAdvisorySqlSnippet,
  buildOriginalPredicatePattern,
  buildSuggestedPredicatePattern,
} from '../lib/advisorySql';
import { formatUtcTimestamp } from '../lib/format';

interface QueryPredicateSectionProps {
  findingRecord: FindingRecord | null;
  evidence: FindingEvidenceResponse | null;
  recommendation: FindingRecommendation | null;
  recommendationError: string | null;
}

export function QueryPredicateSection({
  findingRecord,
  evidence,
  recommendation,
  recommendationError,
}: QueryPredicateSectionProps) {
  const { status: copyStatus, copy } = useCopyToClipboard();
  const rewrite = recommendation?.rewrite ?? null;
  const evidenceItems = evidence?.evidence ?? findingRecord?.evidence ?? [];
  const predicateEvidence = evidenceItems.find((item) => item.id === 'E3');

  return (
    <section aria-labelledby="query-text-heading" className="section">
      <div className="section-heading">
        <h2 id="query-text-heading">Query text & predicate patterns</h2>
        <StatusBadge tone="synthetic">Advisory formatting</StatusBadge>
      </div>
      <p className="section-note">
        Raw query text is intentionally not returned by the fixture-only API. Readable SQL patterns
        and advisory snippets are rendered from typed API fields for review only.
      </p>

      {recommendationError ? (
        <InlineError
          title="Recommendation details unavailable"
          message={`Rewrite details could not be loaded (${recommendationError}).`}
        />
      ) : null}

      {rewrite ? (
        <>
          <div className="pattern-grid">
            <article className="pattern-card">
              <div className="pattern-card__header">
                <h3>Original predicate pattern</h3>
                <StatusBadge tone="neutral">Bounded QRY-01 shape</StatusBadge>
              </div>
              <pre className="code-block" aria-label="Original predicate pattern">
                <code>{buildOriginalPredicatePattern(rewrite)}</code>
              </pre>
              <p className="pattern-card__caption">
                Non-SARGable residual on UTC <code>datetime2</code> column {rewrite.column_id}.
                {predicateEvidence ? ` Evidence ${predicateEvidence.id}: ${predicateEvidence.statement}` : ''}
              </p>
            </article>
            <article className="pattern-card pattern-card--suggested">
              <div className="pattern-card__header">
                <h3>Suggested predicate pattern</h3>
                <StatusBadge tone="success">Typed UTC half-open range</StatusBadge>
              </div>
              <pre className="code-block" aria-label="Suggested predicate pattern">
                <code>{buildSuggestedPredicatePattern(rewrite)}</code>
              </pre>
              <p className="pattern-card__caption">
                Parameters {rewrite.start_parameter_name} and {rewrite.end_parameter_name} use{' '}
                <code>{rewrite.parameter_sql_type}</code>. Supported year domain{' '}
                {rewrite.minimum_year}–{rewrite.maximum_year}.
              </p>
            </article>
          </div>

          <article className="card advisory-snippet-card">
            <div className="card-heading-row">
              <div>
                <h3>Advisory SQL snippet</h3>
                <p className="muted">
                  Copy for DBA review. This application has no SQL execution capability.
                </p>
              </div>
              <button
                type="button"
                className="button button--primary"
                onClick={() => void copy(buildAdvisorySqlSnippet(rewrite))}
              >
                {copyStatus === 'copied' ? (
                  <CheckIcon width={16} height={16} />
                ) : (
                  <CopyIcon width={16} height={16} />
                )}
                {copyStatus === 'copied' ? 'Copied' : 'Copy advisory SQL'}
              </button>
            </div>
            <pre className="code-block code-block--snippet" data-testid="advisory-sql-snippet">
              <code>{buildAdvisorySqlSnippet(rewrite)}</code>
            </pre>
            <p className="copy-status" role="status" aria-live="polite">
              {copyStatus === 'copied'
                ? 'Advisory snippet copied to the clipboard.'
                : copyStatus === 'failed'
                  ? 'Clipboard unavailable. Select and copy the snippet manually.'
                  : ''}
            </p>
          </article>

          <div className="info-grid">
            <article className="card">
              <h3>Application binding</h3>
              <p>{rewrite.application_binding}</p>
              <dl className="detail-list detail-list--compact">
                <div>
                  <dt>Start parameter</dt>
                  <dd className="mono">{rewrite.start_parameter_name}</dd>
                </div>
                <div>
                  <dt>End parameter</dt>
                  <dd className="mono">{rewrite.end_parameter_name}</dd>
                </div>
                <div>
                  <dt>Parameter type</dt>
                  <dd className="mono">{rewrite.parameter_sql_type}</dd>
                </div>
                <div>
                  <dt>Example bounds</dt>
                  <dd>
                    {rewrite.start_utc || rewrite.end_utc
                      ? `${formatUtcTimestamp(rewrite.start_utc)} → ${formatUtcTimestamp(rewrite.end_utc)}`
                      : 'Bound per validated requested year'}
                  </dd>
                </div>
              </dl>
            </article>
            <article className="card">
              <h3>Semantics to preserve</h3>
              <ul className="check-list">
                {rewrite.semantics.map((item) => (
                  <li key={item}>{item}</li>
                ))}
              </ul>
            </article>
          </div>
        </>
      ) : (
        <article className="card card--muted">
          <h3>No query text or rewrite pattern available</h3>
          <p>
            No bound predicate features were supplied for query {findingRecord?.query_id ?? 'this query'}.
            The advisor does not fabricate query text, rewrites or SQL snippets from exposure alone.
          </p>
          {predicateEvidence ? (
            <p className="muted">Evidence {predicateEvidence.id}: {predicateEvidence.statement}</p>
          ) : null}
        </article>
      )}
    </section>
  );
}
