import { render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { makeAnalysis, makeFindings } from '../test/fixtures';
import { DashboardPage } from './DashboardPage';
import { QueryDetailPage } from './QueryDetailPage';

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json' },
  });
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('page-level states', () => {
  it('shows the unavailable-service state when the API cannot be reached', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')));
    render(<DashboardPage />);

    expect(await screen.findByTestId('api-unavailable-state')).toHaveTextContent(
      'Advisor API unavailable',
    );
    expect(screen.getByRole('button', { name: /Retry connection/i })).toBeInTheDocument();
  });

  it('shows demo-disabled state for a structured 404', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(
        jsonResponse(
          {
            error: {
              code: 'demo_disabled',
              message: 'Demo mode is disabled for this service.',
              status: 404,
            },
          },
          404,
        ),
      ),
    );
    render(<DashboardPage />);

    expect(await screen.findByTestId('demo-disabled-state')).toHaveTextContent(
      'Demo data is disabled',
    );
  });

  it('loads an empty workload from the API without crashing', async () => {
    const analysis = makeAnalysis({ queries: [] });
    const findings = makeFindings({ findings: [] });
    vi.stubGlobal(
      'fetch',
      vi.fn().mockImplementation((path: string) =>
        Promise.resolve(
          jsonResponse(path.includes('findings') ? findings : analysis),
        ),
      ),
    );
    render(<DashboardPage />);

    expect(await screen.findByTestId('empty-workload-state')).toHaveTextContent(
      'No queries in this workload',
    );
  });

  it('shows an unknown query state for an API 404', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(
        jsonResponse(
          {
            error: {
              code: 'query_not_found',
              message: 'The requested synthetic query was not found in demo mode.',
              status: 404,
            },
          },
          404,
        ),
      ),
    );
    render(<QueryDetailPage queryId="999" />);

    expect(await screen.findByTestId('query-not-found-state')).toHaveTextContent(
      'Query 999 not found',
    );
    expect(screen.getByRole('link', { name: /Back to workload dashboard/i })).toHaveAttribute(
      'href',
      '/',
    );
  });
});
