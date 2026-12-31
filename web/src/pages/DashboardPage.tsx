import { advisorApi, toApiRequestError, type ApiRequestError } from '../api/client';
import type { AnalysisSummary, FindingsResponse } from '../api/types';
import { LoadingPanel, StatePanel } from '../components/StatePanel';
import { useAsync } from '../hooks/useAsync';
import { DashboardView } from './DashboardView';

export interface DashboardData {
  analysis: AnalysisSummary;
  findings: FindingsResponse | null;
  findingsError: ApiRequestError | null;
}

async function loadDashboard(signal: AbortSignal): Promise<DashboardData> {
  const [analysisResult, findingsResult] = await Promise.allSettled([
    advisorApi.getAnalysis(signal),
    advisorApi.getFindings(signal),
  ]);

  if (analysisResult.status === 'rejected') {
    throw analysisResult.reason;
  }

  return {
    analysis: analysisResult.value,
    findings: findingsResult.status === 'fulfilled' ? findingsResult.value : null,
    findingsError:
      findingsResult.status === 'rejected' ? toApiRequestError(findingsResult.reason) : null,
  };
}

export function DashboardPage() {
  const { status, data, error, reload } = useAsync(loadDashboard, []);

  if (status === 'loading') {
    return (
      <div className="page">
        <LoadingPanel label="Loading synthetic workload…" />
      </div>
    );
  }

  if (status === 'error' || data === null) {
    return (
      <div className="page">
        <DashboardError error={error} onRetry={reload} />
      </div>
    );
  }

  return <DashboardView data={data} />;
}

export function DashboardError({
  error,
  onRetry,
}: {
  error: ApiRequestError | null;
  onRetry: () => void;
}) {
  if (error?.code === 'demo_disabled') {
    return (
      <StatePanel
        tone="warning"
        title="Demo data is disabled"
        testId="demo-disabled-state"
      >
        <p>
          The Advisor API is running with <code>Advisor:Demo:Enabled=false</code>. Restart the API
          with demo mode enabled to load the bundled synthetic workload.
        </p>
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
          The dashboard could not reach the local read-only API. Start the backend on loopback with{' '}
          <code>dotnet run --project src/Advisor.Api</code> and retry. No live SQL Server or
          external service is contacted by this demo.
        </p>
      </StatePanel>
    );
  }

  return (
    <StatePanel
      tone="danger"
      title="Unable to load the workload"
      actionLabel="Retry"
      onAction={onRetry}
      testId="dashboard-error-state"
    >
      <p>{error?.message ?? 'The synthetic workload could not be loaded.'}</p>
      {error?.code ? <p className="muted">Error code: {error.code}</p> : null}
    </StatePanel>
  );
}
