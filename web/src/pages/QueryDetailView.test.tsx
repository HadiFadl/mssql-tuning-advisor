import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { makeQ42Case, makeQ77Case } from '../test/fixtures';
import { QueryDetailView } from './QueryDetailView';

afterEach(() => {
  vi.restoreAllMocks();
});

describe('QueryDetailView', () => {
  it('renders the Q42 rewrite, covering index explanation, categories and validation', () => {
    render(<QueryDetailView data={makeQ42Case()} />);

    expect(screen.getByRole('heading', { name: 'Query 42' })).toBeInTheDocument();
    expect(screen.getByTestId('detail-executions')).toHaveTextContent('1,200');
    expect(screen.getByTestId('detail-cpu')).toHaveTextContent('36 s');
    expect(screen.getByTestId('detail-duration')).toHaveTextContent('240 s');
    expect(screen.getByTestId('detail-reads')).toHaveTextContent('1.8 million');
    expect(screen.getByTestId('detail-mean-duration')).toHaveTextContent('200 ms');
    expect(screen.getByTestId('detail-exposure')).toHaveTextContent('18.5');
    expect(screen.getByText(/not predicted savings/i)).toBeInTheDocument();

    const categories = screen.getByTestId('execution-categories-card');
    expect(categories).toHaveTextContent('Regular');
    expect(categories).toHaveTextContent('Aborted');
    expect(categories).toHaveTextContent('Exception');
    expect(within(categories).getByText('1,200')).toBeInTheDocument();
    expect(within(categories).getByText('5')).toBeInTheDocument();
    expect(within(categories).getByText('1')).toBeInTheDocument();

    const waits = screen.getByTestId('wait-card');
    expect(waits).toHaveTextContent('Buffer IO');
    expect(waits).toHaveTextContent('3,600 ms');
    expect(waits).toHaveTextContent('Lock');
    expect(waits).toHaveTextContent('150 ms');

    expect(screen.getByLabelText('Original predicate pattern')).toHaveTextContent(
      'YEAR(column 3) = @year',
    );
    expect(screen.getByLabelText('Suggested predicate pattern')).toHaveTextContent(
      'column 3 >= @startUtc AND column 3 < @endUtc',
    );
    expect(screen.getByTestId('advisory-sql-snippet')).toHaveTextContent(
      'WHERE column 3 >= @startUtc AND column 3 < @endUtc',
    );

    expect(screen.getByTestId('withheld-index-explanation')).toHaveTextContent(
      'Why another covering index is unnecessary',
    );
    const index = screen.getByTestId('existing-index-0');
    expect(index).toHaveTextContent('Column 2');
    expect(index).toHaveTextContent('Column 3');
    expect(index).toHaveTextContent('Column 4');
    expect(index).toHaveTextContent('Implicit clustered key');
    expect(index).toHaveTextContent('Column 1');
    expect(index).toHaveTextContent('Supporting covering index');
    expect(index).toHaveTextContent('Not hypothetical');
    expect(index).not.toHaveTextContent('Hypothetical');

    expect(screen.getByTestId('validation-checklist')).toHaveTextContent(
      'Compare multisets, metadata and declared ordering with duplicates and NULLs.',
    );
    expect(screen.queryByRole('button', { name: /execute|deploy/i })).not.toBeInTheDocument();
  });

  it('copies advisory SQL without any execution control', async () => {
    const user = userEvent.setup();
    const writeText = vi
      .spyOn(navigator.clipboard, 'writeText')
      .mockResolvedValue(undefined);
    render(<QueryDetailView data={makeQ42Case()} />);

    await user.click(screen.getByRole('button', { name: /Copy advisory SQL/i }));
    expect(writeText).toHaveBeenCalledTimes(1);
    expect(writeText.mock.calls[0][0]).toContain(
      'WHERE column 3 >= @startUtc AND column 3 < @endUtc',
    );
    expect(await screen.findByRole('button', { name: /Copied/i })).toBeInTheDocument();
    expect(screen.getByText(/Advisory snippet copied/i)).toBeInTheDocument();
  });

  it('renders Q77 insufficient evidence without fabricated rewrite, index or estimates', () => {
    render(<QueryDetailView data={makeQ77Case()} />);

    expect(screen.getByRole('heading', { name: 'Query 77' })).toBeInTheDocument();
    expect(screen.getByTestId('detail-exposure')).toHaveTextContent('81.5');
    expect(screen.getByTestId('insufficient-evidence-callout')).toHaveTextContent(
      'Diagnostic evidence is insufficient.',
    );
    expect(
      screen.getAllByText(/no bound diagnostic features or catalog snapshot/i).length,
    ).toBeGreaterThan(0);
    expect(screen.getByText('No query text or rewrite pattern available')).toBeInTheDocument();
    expect(screen.queryByTestId('advisory-sql-snippet')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Copy advisory SQL/i })).not.toBeInTheDocument();
    expect(screen.getByTestId('index-analysis-unavailable')).toHaveTextContent(
      'Index recommendation withheld — catalog evidence unavailable.',
    );
    expect(screen.queryByTestId('existing-index-0')).not.toBeInTheDocument();
    expect(screen.getByTestId('wait-card')).toHaveTextContent('Wait capture unavailable');
    expect(screen.getByTestId('wait-card')).toHaveTextContent(
      'Missing waits are reported as unavailable, never as zero-filled data.',
    );
    expect(screen.getByTestId('validation-checklist')).toHaveTextContent(
      'Capture bound predicate features, predicate column type and UTC date semantics.',
    );
  });

  it('keeps loaded metrics visible when sub-resources fail', () => {
    const base = makeQ42Case();
    const data = makeQ42Case({
      history: {
        data: null,
        error: {
          name: 'ApiRequestError',
          message: 'History unavailable',
          code: 'internal_error',
          status: 500,
        } as never,
      },
      finding: {
        data: base.finding.data,
        error: {
          name: 'ApiRequestError',
          message: 'Finding endpoint failed',
          code: 'internal_error',
          status: 500,
        } as never,
      },
      recommendation: {
        data: null,
        error: {
          name: 'ApiRequestError',
          message: 'Recommendation endpoint failed',
          code: 'internal_error',
          status: 500,
        } as never,
      },
    });
    render(<QueryDetailView data={data} />);

    expect(screen.getByTestId('detail-exposure')).toHaveTextContent('18.5');
    expect(screen.getByText(/Interval history unavailable/i)).toBeInTheDocument();
    expect(screen.getAllByText(/Finding record unavailable/i).length).toBeGreaterThan(0);
    expect(screen.getAllByText(/Recommendation unavailable/i).length).toBeGreaterThan(0);
  });
});
