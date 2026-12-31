import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { makeAnalysis, makeFindings } from '../test/fixtures';
import { DashboardView } from './DashboardView';

function renderDashboard(overrides: Partial<Parameters<typeof DashboardView>[0]['data']> = {}) {
  return render(
    <DashboardView
      data={{
        analysis: makeAnalysis(),
        findings: makeFindings(),
        findingsError: null,
        ...overrides,
      }}
    />,
  );
}

describe('DashboardView', () => {
  it('shows workload totals, period, source and synthetic distinction', () => {
    renderDashboard();

    expect(screen.getByRole('heading', { name: 'Workload dashboard' })).toBeInTheDocument();
    expect(screen.getAllByText('Synthetic demonstration data').length).toBeGreaterThan(0);
    expect(screen.getByTestId('total-executions')).toHaveTextContent('4,200');
    expect(screen.getByTestId('total-cpu')).toHaveTextContent('180 s');
    expect(screen.getByTestId('total-duration')).toHaveTextContent('1,200 s');
    expect(screen.getByTestId('total-reads')).toHaveTextContent('12 million');
    expect(screen.getAllByText('Synthetic raw microsecond fixture').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Complete window').length).toBeGreaterThan(0);
    expect(screen.getByText(/not a predicted performance saving/i)).toBeInTheDocument();
  });

  it('ranks Q77 above Q42 and displays Q42 mandatory values', () => {
    renderDashboard();

    const rows = screen.getAllByRole('row').slice(1);
    expect(rows[0]).toHaveAttribute('data-testid', 'query-row-77');
    expect(rows[1]).toHaveAttribute('data-testid', 'query-row-42');

    const q77 = screen.getByTestId('query-row-77');
    expect(q77).toHaveTextContent('81.5');
    expect(q77).toHaveTextContent('3,000');
    expect(q77).toHaveTextContent('Wait capture unavailable');

    const q42 = screen.getByTestId('query-row-42');
    expect(q42).toHaveTextContent('1,200');
    expect(q42).toHaveTextContent('36 s');
    expect(q42).toHaveTextContent('240 s');
    expect(q42).toHaveTextContent('1.8 million');
    expect(q42).toHaveTextContent('200 ms');
    expect(q42).toHaveTextContent('18.5');
    expect(within(q42).getByRole('link', { name: 'Query 42' })).toHaveAttribute(
      'href',
      '/queries/42',
    );
  });

  it('supports search, filtering and sorting', async () => {
    const user = userEvent.setup();
    renderDashboard();

    await user.type(screen.getByLabelText('Search queries'), '42');
    expect(screen.queryByTestId('query-row-77')).not.toBeInTheDocument();
    expect(screen.getByTestId('query-row-42')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Clear filters' }));
    await user.selectOptions(screen.getByLabelText('Evidence grade'), 'clue');
    expect(screen.getByTestId('query-row-77')).toBeInTheDocument();
    expect(screen.queryByTestId('query-row-42')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Clear filters' }));
    const exposureHeader = screen.getByRole('columnheader', { name: /Exposure/i });
    expect(exposureHeader).toHaveAttribute('aria-sort', 'none');
    await user.click(within(exposureHeader).getByRole('button'));
    expect(exposureHeader).toHaveAttribute('aria-sort', 'descending');
    expect(screen.getAllByRole('row')[1]).toHaveAttribute('data-testid', 'query-row-77');
    await user.click(within(exposureHeader).getByRole('button'));
    expect(exposureHeader).toHaveAttribute('aria-sort', 'ascending');
    expect(screen.getAllByRole('row')[1]).toHaveAttribute('data-testid', 'query-row-42');
  });

  it('shows incomplete-window warnings and unavailable exposure without zero-filling', () => {
    const analysis = makeAnalysis({
      coverage: {
        window_complete: false,
        input_format: 'raw_microseconds',
        query_count: 2,
        interval_count: 2,
        diagnostic_case_count: 1,
        wait_capture_available: false,
      },
      window: {
        start_utc: '2026-01-05T08:00:00Z',
        end_utc: '2026-01-05T10:00:00Z',
        complete: false,
      },
      queries: [
        {
          ...makeAnalysis().queries[0],
          exposure_points: null,
          mean_duration_ms: null,
          wait_capture_available: false,
          wait_milliseconds: null,
        },
      ],
    });
    renderDashboard({ analysis });

    expect(screen.getByText(/Incomplete observation window/i)).toBeInTheDocument();
    const row = screen.getByTestId('query-row-77');
    expect(row).toHaveTextContent('Unavailable');
    expect(row).not.toHaveTextContent('0 exposure points');
  });

  it('shows an empty workload state and a partial finding-summary error', () => {
    const analysis = makeAnalysis({ queries: [] });
    renderDashboard({
      analysis,
      findings: null,
      findingsError: {
        name: 'ApiRequestError',
        message: 'Findings endpoint failed.',
        code: 'internal_error',
        status: 500,
      } as never,
    });

    expect(screen.getByTestId('empty-workload-state')).toBeInTheDocument();
    expect(screen.getByText(/Finding summaries unavailable/i)).toBeInTheDocument();
  });
});
