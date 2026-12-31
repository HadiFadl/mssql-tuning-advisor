import { useMemo, useState } from 'react';
import type { FindingRow, RankedQuery } from '../api/types';
import {
  ArrowDownIcon,
  ArrowRightIcon,
  ArrowUpDownIcon,
  ArrowUpIcon,
  DatabaseIcon,
  SearchIcon,
} from '../components/Icons';
import { MetricCard } from '../components/MetricCard';
import { StatePanel } from '../components/StatePanel';
import { StatusBadge, actionTone, gradeTone } from '../components/StatusBadge';
import { Link } from '../router';
import {
  actionLabel,
  formatDurationMs,
  formatExactMs,
  formatExposure,
  formatInteger,
  formatLogicalReads,
  formatReadPagesExact,
  formatUtcTimestamp,
  gradeLabel,
  inputFormatLabel,
} from '../lib/format';
import type { DashboardData } from './DashboardPage';

type SortKey =
  | 'rank'
  | 'query_id'
  | 'exposure_points'
  | 'calls'
  | 'cpu_ms'
  | 'duration_ms'
  | 'read_pages'
  | 'mean_duration_ms';

type SortDirection = 'asc' | 'desc';

interface ColumnDefinition {
  key: SortKey;
  label: string;
  description?: string;
}

const columns: ColumnDefinition[] = [
  { key: 'rank', label: 'Rank' },
  { key: 'query_id', label: 'Query' },
  {
    key: 'exposure_points',
    label: 'Exposure',
    description: 'Observed workload exposure points (0–100). Not predicted savings.',
  },
  { key: 'calls', label: 'Executions' },
  { key: 'cpu_ms', label: 'CPU time' },
  { key: 'duration_ms', label: 'Duration' },
  { key: 'read_pages', label: 'Logical reads' },
  { key: 'mean_duration_ms', label: 'Mean duration' },
];

function numericValue(query: RankedQuery, key: SortKey): number | null {
  switch (key) {
    case 'rank':
      return query.rank;
    case 'query_id':
      return query.query_id;
    case 'exposure_points':
      return query.exposure_points;
    case 'calls':
      return query.regular.calls;
    case 'cpu_ms':
      return query.regular.cpu_ms;
    case 'duration_ms':
      return query.regular.duration_ms;
    case 'read_pages':
      return query.regular.read_pages;
    case 'mean_duration_ms':
      return query.mean_duration_ms;
  }
}

function compareQueries(left: RankedQuery, right: RankedQuery, key: SortKey, direction: SortDirection): number {
  const leftValue = numericValue(left, key);
  const rightValue = numericValue(right, key);
  const multiplier = direction === 'asc' ? 1 : -1;

  if (leftValue === null && rightValue === null) {
    return left.rank - right.rank;
  }

  if (leftValue === null) {
    return 1;
  }

  if (rightValue === null) {
    return -1;
  }

  if (leftValue === rightValue) {
    return left.rank - right.rank;
  }

  return (leftValue - rightValue) * multiplier;
}

function SortHeader({
  column,
  sortKey,
  sortDirection,
  onSort,
}: {
  column: ColumnDefinition;
  sortKey: SortKey;
  sortDirection: SortDirection;
  onSort: (key: SortKey) => void;
}) {
  const active = sortKey === column.key;
  const ariaSort = active ? (sortDirection === 'asc' ? 'ascending' : 'descending') : 'none';
  return (
    <th scope="col" aria-sort={ariaSort} title={column.description}>
      <button
        type="button"
        className={`sort-button${active ? ' sort-button--active' : ''}`}
        onClick={() => onSort(column.key)}
      >
        <span>{column.label}</span>
        {active ? (
          sortDirection === 'asc' ? (
            <ArrowUpIcon width={14} height={14} />
          ) : (
            <ArrowDownIcon width={14} height={14} />
          )
        ) : (
          <ArrowUpDownIcon width={14} height={14} />
        )}
      </button>
    </th>
  );
}

export function DashboardView({ data }: { data: DashboardData }) {
  const { analysis, findings, findingsError } = data;
  const [search, setSearch] = useState('');
  const [gradeFilter, setGradeFilter] = useState('all');
  const [sortKey, setSortKey] = useState<SortKey>('rank');
  const [sortDirection, setSortDirection] = useState<SortDirection>('asc');

  const findingsByQueryId = useMemo(() => {
    const map = new Map<number, FindingRow>();
    findings?.findings.forEach((finding) => map.set(finding.query_id, finding));
    return map;
  }, [findings]);

  const availableGrades = useMemo(() => {
    const grades = new Set<string>();
    findings?.findings.forEach((finding) => grades.add(finding.grade));
    return Array.from(grades).sort();
  }, [findings]);

  const visibleQueries = useMemo(() => {
    const term = search.trim().toLowerCase();
    return analysis.queries
      .filter((query) => {
        const finding = findingsByQueryId.get(query.query_id);
        if (gradeFilter !== 'all' && finding?.grade !== gradeFilter) {
          return false;
        }

        if (term.length === 0) {
          return true;
        }

        const haystack = [
          String(query.query_id),
          query.finding_id,
          finding?.grade ?? '',
          finding?.action ?? '',
          finding?.action ? actionLabel(finding.action) : '',
          finding?.review_status ?? '',
        ]
          .join(' ')
          .toLowerCase();
        return haystack.includes(term);
      })
      .sort((left, right) => compareQueries(left, right, sortKey, sortDirection));
  }, [analysis.queries, findingsByQueryId, gradeFilter, search, sortKey, sortDirection]);

  const handleSort = (key: SortKey) => {
    if (key === sortKey) {
      setSortDirection((direction) => (direction === 'asc' ? 'desc' : 'asc'));
      return;
    }

    setSortKey(key);
    setSortDirection(key === 'rank' || key === 'query_id' ? 'asc' : 'desc');
  };

  const totals = analysis.totals.regular;
  const hasActiveFilters = search.trim().length > 0 || gradeFilter !== 'all';
  const clearFilters = () => {
    setSearch('');
    setGradeFilter('all');
  };

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <div className="eyebrow">
            <StatusBadge tone="synthetic">Synthetic workload</StatusBadge>
            <span>Fixture-only review</span>
          </div>
          <h1>Workload dashboard</h1>
          <p className="page-subtitle">
            Rank observed regular query work, inspect data coverage and open a query review. Ranking
            uses exposure only; measured savings remain unknown.
          </p>
        </div>
        <div className="page-header__meta">
          <StatusBadge tone={analysis.coverage.window_complete ? 'success' : 'warning'}>
            {analysis.coverage.window_complete ? 'Complete window' : 'Incomplete window'}
          </StatusBadge>
          <StatusBadge tone="synthetic">{inputFormatLabel(analysis.coverage.input_format)}</StatusBadge>
        </div>
      </header>

      {!analysis.coverage.window_complete ? (
        <div className="callout callout--warning" role="status">
          <strong>Incomplete observation window.</strong> Exposure scores are suppressed and
          findings require more evidence before any change is proposed.
        </div>
      ) : null}

      <section aria-labelledby="workload-totals-heading" className="section">
        <div className="section-heading">
          <h2 id="workload-totals-heading">Workload totals</h2>
          <span className="muted">Regular executions only · synthetic fixture</span>
        </div>
        <div className="metric-grid metric-grid--four">
          <MetricCard
            label="Executions"
            value={formatInteger(totals.calls)}
            unit="regular"
            detail="Completed regular calls across the observation window"
            testId="total-executions"
          />
          <MetricCard
            label="CPU time"
            value={formatDurationMs(totals.cpu_ms)}
            detail={`${formatExactMs(totals.cpu_ms)} total`}
            testId="total-cpu"
          />
          <MetricCard
            label="Total duration"
            value={formatDurationMs(totals.duration_ms)}
            detail={`${formatExactMs(totals.duration_ms)} total`}
            testId="total-duration"
          />
          <MetricCard
            label="Logical reads"
            value={formatLogicalReads(totals.read_pages)}
            unit="logical reads"
            detail={`${formatReadPagesExact(totals.read_pages)} total`}
            testId="total-reads"
          />
        </div>
      </section>

      <section aria-labelledby="observation-heading" className="section">
        <div className="section-heading">
          <h2 id="observation-heading">Observation period & data source</h2>
          <StatusBadge tone="synthetic">Synthetic demonstration data</StatusBadge>
        </div>
        <div className="info-grid">
          <article className="card">
            <h3>
              <DatabaseIcon width={17} height={17} />
              Observation window
            </h3>
            <dl className="detail-list">
              <div>
                <dt>Start (UTC)</dt>
                <dd>{formatUtcTimestamp(analysis.window.start_utc)}</dd>
              </div>
              <div>
                <dt>End (UTC)</dt>
                <dd>{formatUtcTimestamp(analysis.window.end_utc)}</dd>
              </div>
              <div>
                <dt>Completeness</dt>
                <dd>
                  <StatusBadge tone={analysis.window.complete ? 'success' : 'warning'}>
                    {analysis.window.complete ? 'Complete window' : 'Incomplete window'}
                  </StatusBadge>
                </dd>
              </div>
              <div>
                <dt>Database epoch</dt>
                <dd className="mono">{analysis.db_epoch}</dd>
              </div>
            </dl>
          </article>
          <article className="card">
            <h3>Source & coverage</h3>
            <dl className="detail-list">
              <div>
                <dt>Source</dt>
                <dd>{inputFormatLabel(analysis.coverage.input_format)}</dd>
              </div>
              <div>
                <dt>Queries / intervals</dt>
                <dd>
                  {formatInteger(analysis.coverage.query_count)} queries ·{' '}
                  {formatInteger(analysis.coverage.interval_count)} intervals
                </dd>
              </div>
              <div>
                <dt>Diagnostic cases</dt>
                <dd>{formatInteger(analysis.coverage.diagnostic_case_count)} bound case(s)</dd>
              </div>
              <div>
                <dt>Wait capture</dt>
                <dd>
                  {analysis.coverage.wait_capture_available ? (
                    <StatusBadge tone="success">Available where captured</StatusBadge>
                  ) : (
                    <StatusBadge tone="warning">Unavailable</StatusBadge>
                  )}
                </dd>
              </div>
            </dl>
          </article>
        </div>
      </section>

      <section aria-labelledby="ranked-queries-heading" className="section">
        <div className="section-heading section-heading--wrap">
          <div>
            <h2 id="ranked-queries-heading">Ranked queries</h2>
            <span className="muted">
              Exposure score ranks observed workload; it is not a predicted performance saving.
            </span>
          </div>
          <div className="table-controls" role="search">
            <div className="field field--search">
              <label htmlFor="query-search">Search queries</label>
              <div className="input-with-icon">
                <SearchIcon width={16} height={16} />
                <input
                  id="query-search"
                  type="search"
                  value={search}
                  onChange={(event) => setSearch(event.target.value)}
                  placeholder="Query ID, action, grade…"
                  autoComplete="off"
                />
              </div>
            </div>
            <div className="field">
              <label htmlFor="grade-filter">Evidence grade</label>
              <select
                id="grade-filter"
                value={gradeFilter}
                onChange={(event) => setGradeFilter(event.target.value)}
              >
                <option value="all">All evidence grades</option>
                {availableGrades.map((grade) => (
                  <option key={grade} value={grade}>
                    {gradeLabel(grade)}
                  </option>
                ))}
              </select>
            </div>
            {hasActiveFilters ? (
              <button type="button" className="button button--ghost" onClick={clearFilters}>
                Clear filters
              </button>
            ) : null}
          </div>
        </div>

        {findingsError ? (
          <div className="inline-error" role="status">
            <strong>Finding summaries unavailable.</strong>
            <span>
              Ranked workload rows loaded, but evidence grades and actions could not be loaded (
              {findingsError.message}).
            </span>
          </div>
        ) : null}

        {analysis.queries.length === 0 ? (
          <StatePanel
            tone="empty"
            title="No queries in this workload"
            testId="empty-workload-state"
          >
            <p>
              The analysis returned no regular query activity for this observation window. Missing
              metrics are shown as unavailable rather than zero.
            </p>
          </StatePanel>
        ) : visibleQueries.length === 0 ? (
          <StatePanel tone="empty" title="No queries match your filters">
            <p>Adjust the search term or evidence grade filter to see ranked queries.</p>
            <button type="button" className="button button--primary" onClick={clearFilters}>
              Clear filters
            </button>
          </StatePanel>
        ) : (
          <>
            <p className="table-scroll-hint">Scroll the table horizontally to view all columns.</p>
            <div className="table-wrapper" tabIndex={0} aria-label="Ranked workload queries table">
            <table className="data-table">
              <caption className="sr-only">
                Ranked synthetic queries ordered by exposure. Exposure points are observed workload
                exposure, not predicted savings.
              </caption>
              <thead>
                <tr>
                  {columns.map((column) => (
                    <SortHeader
                      key={column.key}
                      column={column}
                      sortKey={sortKey}
                      sortDirection={sortDirection}
                      onSort={handleSort}
                    />
                  ))}
                  <th scope="col">Finding</th>
                  <th scope="col">
                    <span className="sr-only">Review</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {visibleQueries.map((query) => {
                  const finding = findingsByQueryId.get(query.query_id);
                  const detailPath = `/queries/${query.query_id}`;
                  return (
                    <tr key={query.query_id} data-testid={`query-row-${query.query_id}`}>
                      <td className="numeric">{query.rank}</td>
                      <td>
                        <Link to={detailPath} className="query-link">
                          Query {query.query_id}
                        </Link>
                        <div className="cell-subtext">Plan {query.plan_ids.join(', ') || 'Unavailable'}</div>
                      </td>
                      <td className="numeric">
                        <span className="exposure-value">
                          {formatExposure(query.exposure_points)}
                        </span>
                        {query.exposure_points !== null ? (
                          <div className="cell-subtext">exposure points</div>
                        ) : (
                          <div className="cell-subtext">not scored</div>
                        )}
                      </td>
                      <td className="numeric">{formatInteger(query.regular.calls)}</td>
                      <td className="numeric">
                        {formatDurationMs(query.regular.cpu_ms)}
                        <div className="cell-subtext">{formatExactMs(query.regular.cpu_ms)}</div>
                      </td>
                      <td className="numeric">
                        {formatDurationMs(query.regular.duration_ms)}
                        <div className="cell-subtext">{formatExactMs(query.regular.duration_ms)}</div>
                      </td>
                      <td className="numeric">
                        {formatLogicalReads(query.regular.read_pages)}
                        <div className="cell-subtext">{formatReadPagesExact(query.regular.read_pages)}</div>
                      </td>
                      <td className="numeric">
                        {query.mean_duration_ms === null
                          ? 'Unavailable'
                          : `${formatExactMs(query.mean_duration_ms)}`}
                      </td>
                      <td>
                        {finding ? (
                          <div className="badge-stack">
                            <StatusBadge tone={gradeTone(finding.grade)}>
                              {gradeLabel(finding.grade)}
                            </StatusBadge>
                            <StatusBadge tone={actionTone(finding.action)}>
                              {actionLabel(finding.action)}
                            </StatusBadge>
                          </div>
                        ) : (
                          <span className="muted">Unavailable</span>
                        )}
                        {!query.wait_capture_available ? (
                          <div className="cell-subtext">Wait capture unavailable</div>
                        ) : null}
                      </td>
                      <td className="cell-action">
                        <Link to={detailPath} className="button button--small">
                          Review
                          <ArrowRightIcon width={15} height={15} />
                        </Link>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
              </table>
            </div>
          </>
        )}
      </section>
    </div>
  );
}
