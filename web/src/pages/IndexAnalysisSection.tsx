import type {
  ExistingIndexAnalysis,
  FindingRecommendation,
  IndexCandidate,
  IndexAnalysis,
} from '../api/types';
import { LayersIcon } from '../components/Icons';
import { StatusBadge } from '../components/StatusBadge';

function columnToken(column: number) {
  return `Column ${column}`;
}

function ColumnTokens({ columns, emptyLabel }: { columns: number[]; emptyLabel: string }) {
  if (columns.length === 0) {
    return <span className="muted">{emptyLabel}</span>;
  }

  return (
    <span className="token-row">
      {columns.map((column) => (
        <span className="column-token" key={column}>
          {columnToken(column)}
        </span>
      ))}
    </span>
  );
}

function flagLabel(value: boolean | null | undefined, yes: string, no: string): string {
  if (value === true) {
    return yes;
  }

  if (value === false) {
    return no;
  }

  return 'Unknown';
}

function IndexCard({
  index,
  supporting,
  usablePrefix,
}: {
  index: ExistingIndexAnalysis;
  supporting: boolean;
  usablePrefix: boolean;
}) {
  const title = index.name ? `Index '${index.name}'` : `Index ${index.ordinal + 1}`;
  return (
    <article className="index-card" data-testid={`existing-index-${index.ordinal}`}>
      <div className="index-card__header">
        <div className="index-card__title">
          <LayersIcon width={17} height={17} />
          <h3>{title}</h3>
        </div>
        <div className="badge-stack badge-stack--inline">
          {supporting ? <StatusBadge tone="success">Supporting covering index</StatusBadge> : null}
          {usablePrefix ? <StatusBadge tone="info">Usable prefix index</StatusBadge> : null}
          <StatusBadge tone={index.metadata_complete ? 'success' : 'warning'}>
            {index.metadata_complete ? 'Metadata complete' : 'Metadata incomplete'}
          </StatusBadge>
          <StatusBadge tone={index.is_usable ? 'success' : 'warning'}>
            {index.is_usable ? 'Usable' : 'Not usable'}
          </StatusBadge>
          <StatusBadge tone={index.supports_rewrite ? 'success' : 'warning'}>
            {index.supports_rewrite ? 'Supports rewrite' : 'Does not support rewrite'}
          </StatusBadge>
        </div>
      </div>

      <div className="index-visual">
        <div className="index-visual__group">
          <h4>Key order</h4>
          {index.keys.length === 0 ? (
            <span className="muted">No key columns</span>
          ) : (
            <ol className="key-chain">
              {index.keys.map((column, position) => (
                <li key={`${column}-${position}`} className="key-token">
                  <span className="key-token__position">{position + 1}</span>
                  {columnToken(column)}
                </li>
              ))}
            </ol>
          )}
        </div>
        <div className="index-visual__group">
          <h4>Included columns</h4>
          <ColumnTokens columns={index.includes} emptyLabel="None" />
        </div>
        <div className="index-visual__group">
          <h4>Implicit clustered key</h4>
          <ColumnTokens columns={index.implicit_clustered_key_columns} emptyLabel="None" />
        </div>
        <div className="index-visual__group">
          <h4>Leaf coverage</h4>
          <ColumnTokens columns={index.leaf_coverage} emptyLabel="Unavailable" />
        </div>
        <div className="index-visual__group">
          <h4>Missing projection columns</h4>
          <ColumnTokens columns={index.missing_projection_columns} emptyLabel="None" />
        </div>
      </div>

      <dl className="flag-grid">
        <div>
          <dt>Required key order</dt>
          <dd>{index.has_required_key_order ? 'Present' : 'Not present'}</dd>
        </div>
        <div>
          <dt>Status</dt>
          <dd>
            {flagLabel(index.enabled, 'Enabled', 'Disabled')} ·{' '}
            {flagLabel(index.filtered, 'Unfiltered', 'Filtered')} ·{' '}
            {flagLabel(index.hypothetical, 'Hypothetical', 'Not hypothetical')}
          </dd>
        </div>
        <div>
          <dt>Definition</dt>
          <dd>
            {flagLabel(index.unique, 'Unique', 'Nonunique')} ·{' '}
            {flagLabel(index.is_clustered, 'Clustered', 'Nonclustered')} ·{' '}
            {flagLabel(index.primary_key, 'Primary key', 'Not primary key')}
          </dd>
        </div>
      </dl>

      {index.rejection_reasons.length > 0 ? (
        <div className="rejection-box">
          <strong>Why this index is not equivalent</strong>
          <ul>
            {index.rejection_reasons.map((reason) => (
              <li key={reason}>{reason}</li>
            ))}
          </ul>
        </div>
      ) : null}
    </article>
  );
}

function IndexCandidateCard({ candidate }: { candidate: IndexCandidate }) {
  return (
    <article className="index-candidate-card">
      <h3>Lab index candidate</h3>
      <dl className="detail-list detail-list--compact">
        <div>
          <dt>Ordered keys</dt>
          <dd>
            <ColumnTokens columns={candidate.keys} emptyLabel="None" />
          </dd>
        </div>
        <div>
          <dt>Included columns</dt>
          <dd>
            <ColumnTokens columns={candidate.includes} emptyLabel="None" />
          </dd>
        </div>
        <div>
          <dt>Properties</dt>
          <dd>
            {candidate.filtered ? 'Filtered' : 'Unfiltered'} ·{' '}
            {candidate.unique ? 'Unique' : 'Nonunique'}
          </dd>
        </div>
      </dl>
      <p className="muted">Advisory lab alternative only. No DDL is executed.</p>
    </article>
  );
}

function CoverageSummary({ analysis }: { analysis: IndexAnalysis }) {
  return (
    <article className="card">
      <div className="card-heading-row">
        <h3>Coverage requirements</h3>
        <div className="badge-stack badge-stack--inline">
          <StatusBadge tone={analysis.has_covering_support ? 'success' : 'warning'}>
            {analysis.has_covering_support
              ? 'Existing covering support present'
              : 'No equivalent covering support'}
          </StatusBadge>
          {analysis.has_incomplete_index_metadata ? (
            <StatusBadge tone="warning">Incomplete index metadata</StatusBadge>
          ) : null}
        </div>
      </div>
      <dl className="flag-grid flag-grid--four">
        <div>
          <dt>Equality column</dt>
          <dd>{columnToken(analysis.equality_column)}</dd>
        </div>
        <div>
          <dt>Range column</dt>
          <dd>{columnToken(analysis.range_column)}</dd>
        </div>
        <div>
          <dt>Projection</dt>
          <dd>
            <ColumnTokens columns={analysis.projection} emptyLabel="None" />
          </dd>
        </div>
        <div>
          <dt>Clustered key</dt>
          <dd>
            <ColumnTokens columns={analysis.clustered_key} emptyLabel="None" />
          </dd>
        </div>
      </dl>
    </article>
  );
}

export function IndexAnalysisSection({
  recommendation,
}: {
  recommendation: FindingRecommendation;
}) {
  const analysis = recommendation.index_analysis;
  const candidates = recommendation.index_candidates;
  const withheldCoveringIndex = recommendation.withheld_actions.find(
    (action) => action.kind === 'add_covering_index',
  );
  const supportingOrdinals = new Set(
    (analysis?.supporting_indexes ?? []).map((index) => index.ordinal),
  );
  const usablePrefixOrdinals = new Set(
    (analysis?.usable_prefix_indexes ?? []).map((index) => index.ordinal),
  );

  return (
    <section aria-labelledby="index-analysis-heading" className="section">
      <div className="section-heading">
        <h2 id="index-analysis-heading">Index coverage analysis</h2>
        <StatusBadge tone="synthetic">No DDL execution</StatusBadge>
      </div>

      {analysis ? (
        <>
          <CoverageSummary analysis={analysis} />
          {analysis.indexes.length > 0 ? (
            <div className="index-list">
              {analysis.indexes.map((index) => (
                <IndexCard
                  key={`${index.ordinal}-${index.name ?? 'unnamed'}`}
                  index={index}
                  supporting={supportingOrdinals.has(index.ordinal)}
                  usablePrefix={usablePrefixOrdinals.has(index.ordinal)}
                />
              ))}
            </div>
          ) : (
            <article className="card card--muted">
              <h3>No existing index definitions supplied</h3>
              <p>Compare the rewrite alone with additive index alternatives in an isolated lab.</p>
            </article>
          )}
        </>
      ) : (
        <article className="callout callout--warning" data-testid="index-analysis-unavailable">
          <strong>Index recommendation withheld — catalog evidence unavailable.</strong>
          <p>
            {recommendation.reason_to_abstain} No existing index coverage can be evaluated and no
            index recommendation is fabricated.
          </p>
          {withheldCoveringIndex ? (
            <p className="muted">
              Withheld action: {withheldCoveringIndex.description} — {withheldCoveringIndex.reason}
            </p>
          ) : null}
        </article>
      )}

      {candidates.length > 0 ? (
        <div className="candidate-list">
          <h3>Proposed index alternatives for lab comparison</h3>
          <p className="section-note">
            These structural alternatives require an isolated lab comparison, write-cost review and
            DBA approval. They are not executable DDL.
          </p>
          {candidates.map((candidate, index) => (
            <IndexCandidateCard key={`${candidate.keys.join('-')}-${index}`} candidate={candidate} />
          ))}
        </div>
      ) : null}

      {withheldCoveringIndex ? (
        <article className="callout callout--success" data-testid="withheld-index-explanation">
          <strong>Why another covering index is unnecessary</strong>
          <p>{withheldCoveringIndex.reason}</p>
          <p className="muted">
            Withheld: {withheldCoveringIndex.description} Evidence:{' '}
            {withheldCoveringIndex.evidence_ids.join(', ')}.
          </p>
        </article>
      ) : null}

      {candidates.length === 0 && !withheldCoveringIndex && analysis ? (
        <article className="card card--muted">
          <h3>No index change proposed</h3>
          <p>The current evidence does not justify adding or changing an index.</p>
        </article>
      ) : null}
    </section>
  );
}
