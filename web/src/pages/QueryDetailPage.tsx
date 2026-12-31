import { advisorApi, toApiRequestError, type ApiRequestError } from '../api/client';
import type {
  FindingEvidenceResponse,
  FindingRecommendation,
  FindingRecord,
  QueryDetail,
  QueryHistory,
} from '../api/types';
import { LoadingPanel, StatePanel } from '../components/StatePanel';
import { useAsync } from '../hooks/useAsync';
import { Link } from '../router';
import { QueryDetailView } from './QueryDetailView';

export interface QueryCaseData {
  detail: QueryDetail;
  history: { data: QueryHistory | null; error: ApiRequestError | null };
  finding: { data: FindingRecord | null; error: ApiRequestError | null };
  evidence: { data: FindingEvidenceResponse | null; error: ApiRequestError | null };
  recommendation: { data: FindingRecommendation | null; error: ApiRequestError | null };
}

function settledValue<T>(result: PromiseSettledResult<T>): { data: T | null; error: ApiRequestError | null } {
  if (result.status === 'fulfilled') {
    return { data: result.value, error: null };
  }

  return { data: null, error: toApiRequestError(result.reason) };
}

async function loadQueryCase(queryId: string, signal: AbortSignal): Promise<QueryCaseData> {
  const detail = await advisorApi.getQueryDetail(queryId, signal);
  const findingPath = detail.links.finding;
  const [history, finding, evidence, recommendation] = await Promise.allSettled([
    advisorApi.getQueryHistory(detail.links.history, signal),
    advisorApi.getFinding(findingPath, signal),
    advisorApi.getFindingEvidence(findingPath, signal),
    advisorApi.getFindingRecommendation(findingPath, signal),
  ]);

  return {
    detail,
    history: settledValue(history),
    finding: settledValue(finding),
    evidence: settledValue(evidence),
    recommendation: settledValue(recommendation),
  };
}

export function QueryDetailPage({ queryId }: { queryId: string }) {
  const { status, data, error, reload } = useAsync(
    (signal) => loadQueryCase(queryId, signal),
    [queryId],
  );

  if (status === 'loading') {
    return (
      <div className="page">
        <LoadingPanel label={`Loading query ${queryId} review…`} />
      </div>
    );
  }

  if (status === 'error' || data === null) {
    return (
      <div className="page">
        <QueryDetailError queryId={queryId} error={error} onRetry={reload} />
      </div>
    );
  }

  return <QueryDetailView data={data} />;
}

export function QueryDetailError({
  queryId,
  error,
  onRetry,
}: {
  queryId: string;
  error: ApiRequestError | null;
  onRetry: () => void;
}) {
  const backLink = (
    <p>
      <Link to="/" className="button button--primary">
        Back to workload dashboard
      </Link>
    </p>
  );

  if (error?.code === 'query_not_found' || error?.status === 404) {
    return (
      <StatePanel
        tone="warning"
        title={`Query ${queryId} not found`}
        testId="query-not-found-state"
      >
        <p>
          The requested query is not part of the synthetic demo workload. No file or host path is
          disclosed.
        </p>
        {backLink}
      </StatePanel>
    );
  }

  if (error?.code === 'invalid_query_id' || error?.status === 400) {
    return (
      <StatePanel tone="warning" title="Invalid query ID" testId="invalid-query-state">
        <p>Query IDs must be positive integers in the synthetic demo workload.</p>
        {backLink}
      </StatePanel>
    );
  }

  if (error?.code === 'demo_disabled') {
    return (
      <StatePanel tone="warning" title="Demo data is disabled" testId="demo-disabled-state">
        <p>
          The Advisor API is running with <code>Advisor:Demo:Enabled=false</code>. Restart the API
          with demo mode enabled to load synthetic query reviews.
        </p>
        {backLink}
      </StatePanel>
    );
  }

  if (error?.status === 0 || error?.code === 'service_unavailable') {
    return (
      <StatePanel
        tone="danger"
        title="Advisor API unavailable"
        actionLabel="Retry connection"
        onAction={onRetry}
        testId="api-unavailable-state"
      >
        <p>
          The query review could not reach the local read-only API. Confirm the backend is running
          on loopback and retry.
        </p>
        {backLink}
      </StatePanel>
    );
  }

  return (
    <StatePanel
      tone="danger"
      title="Unable to load the query review"
      actionLabel="Retry"
      onAction={onRetry}
      testId="query-error-state"
    >
      <p>{error?.message ?? 'The synthetic query review could not be loaded.'}</p>
      {error?.code ? <p className="muted">Error code: {error.code}</p> : null}
      {backLink}
    </StatePanel>
  );
}
