import { expect, test } from '@playwright/test';

const fixture = process.env.ADVISOR_FIXTURE ?? 'raw';
const sourceLabel =
  fixture === 'aggregated'
    ? 'Synthetic aggregated millisecond fixture'
    : 'Synthetic raw microsecond fixture';

test.describe('dashboard to query review workflow', () => {
  test('shows synthetic workload, Q77 above Q42 and mandatory Q42 values', async ({ page }) => {
    await page.goto('/');

    await expect(page.getByRole('heading', { name: 'Workload dashboard' })).toBeVisible();
    await expect(page.getByText('Synthetic demonstration data').first()).toBeVisible();
    await expect(page.getByText(/Not live SQL Server telemetry/i)).toBeVisible();
    await expect(page.getByText(/not predicted savings/i).first()).toBeVisible();
    await expect(page.getByText(sourceLabel).first()).toBeVisible();

    await expect(page.getByTestId('total-executions')).toContainText('4,200');
    await expect(page.getByTestId('total-cpu')).toContainText('180 s');
    await expect(page.getByTestId('total-duration')).toContainText('1,200 s');
    await expect(page.getByTestId('total-reads')).toContainText('12 million');

    const rows = page.locator('tbody tr');
    await expect(rows).toHaveCount(2);
    await expect(rows.nth(0)).toHaveAttribute('data-testid', 'query-row-77');
    await expect(rows.nth(1)).toHaveAttribute('data-testid', 'query-row-42');

    const q77 = page.getByTestId('query-row-77');
    await expect(q77).toContainText('81.5');
    await expect(q77).toContainText('Clue');
    await expect(q77).toContainText('Collect more evidence');
    await expect(q77).toContainText('Wait capture unavailable');

    const q42 = page.getByTestId('query-row-42');
    await expect(q42).toContainText('18.5');
    await expect(q42).toContainText('1,200');
    await expect(q42).toContainText('36 s');
    await expect(q42).toContainText('240 s');
    await expect(q42).toContainText('1.8 million');
    await expect(q42).toContainText('200 ms');
    await expect(q42).toContainText('Corroborated');
  });

  test('reloads dashboard and query routes without losing data', async ({ page }) => {
    await page.goto('/');
    await expect(page.getByTestId('query-row-42')).toBeVisible();
    await page.reload();
    await expect(page.getByTestId('query-row-42')).toContainText('18.5');

    await page.goto('/queries/42');
    await expect(page.getByRole('heading', { name: 'Query 42' })).toBeVisible();
    await page.reload();
    await expect(page.getByRole('heading', { name: 'Query 42' })).toBeVisible();
    await expect(page.getByTestId('detail-exposure')).toContainText('18.5');
    await expect(page.getByTestId('advisory-sql-snippet')).toContainText(
      'WHERE column 3 >= @startUtc AND column 3 < @endUtc',
    );
  });

  test('supports search, evidence filter and sorting', async ({ page }) => {
    await page.goto('/');

    await page.getByLabel('Search queries').fill('42');
    await expect(page.getByTestId('query-row-77')).toHaveCount(0);
    await expect(page.getByTestId('query-row-42')).toBeVisible();

    await page.getByRole('button', { name: 'Clear filters' }).click();
    await page.getByLabel('Evidence grade').selectOption('clue');
    await expect(page.getByTestId('query-row-77')).toBeVisible();
    await expect(page.getByTestId('query-row-42')).toHaveCount(0);

    await page.getByRole('button', { name: 'Clear filters' }).click();
    const exposureHeader = page.getByRole('columnheader', { name: /Exposure/i });
    await expect(exposureHeader).toHaveAttribute('aria-sort', 'none');
    await exposureHeader.getByRole('button').click();
    await expect(exposureHeader).toHaveAttribute('aria-sort', 'descending');
    await expect(page.locator('tbody tr').nth(0)).toHaveAttribute('data-testid', 'query-row-77');
    await exposureHeader.getByRole('button').click();
    await expect(exposureHeader).toHaveAttribute('aria-sort', 'ascending');
    await expect(page.locator('tbody tr').nth(0)).toHaveAttribute('data-testid', 'query-row-42');
  });

  test('opens Q42 review with rewrite, covering index explanation, categories and copy', async ({
    page,
    context,
  }) => {
    await context.grantPermissions(['clipboard-read', 'clipboard-write']);
    await page.goto('/');
    await page.getByRole('link', { name: 'Query 42' }).click();

    await expect(page).toHaveURL(/\/queries\/42$/);
    await expect(page.getByRole('heading', { name: 'Query 42' })).toBeVisible();
    await expect(page.getByTestId('detail-executions')).toContainText('1,200');
    await expect(page.getByTestId('detail-cpu')).toContainText('36 s');
    await expect(page.getByTestId('detail-duration')).toContainText('240 s');
    await expect(page.getByTestId('detail-reads')).toContainText('1.8 million');
    await expect(page.getByTestId('detail-mean-duration')).toContainText('200 ms');
    await expect(page.getByTestId('detail-exposure')).toContainText('18.5');

    const categories = page.getByTestId('execution-categories-card');
    await expect(categories).toContainText('Regular');
    await expect(categories).toContainText('Aborted');
    await expect(categories).toContainText('Exception');

    const waits = page.getByTestId('wait-card');
    await expect(waits).toContainText('Buffer IO');
    await expect(waits).toContainText('3,600 ms');
    await expect(waits).toContainText('Lock');
    await expect(waits).toContainText('150 ms');

    await expect(page.getByLabel('Original predicate pattern')).toContainText(
      'YEAR(column 3) = @year',
    );
    await expect(page.getByLabel('Suggested predicate pattern')).toContainText(
      'column 3 >= @startUtc AND column 3 < @endUtc',
    );
    await expect(page.getByTestId('advisory-sql-snippet')).toContainText(
      'WHERE column 3 >= @startUtc AND column 3 < @endUtc',
    );

    const index = page.getByTestId('existing-index-0');
    await expect(index).toContainText('Supporting covering index');
    await expect(index).toContainText('Column 2');
    await expect(index).toContainText('Column 3');
    await expect(index).toContainText('Column 4');
    await expect(index).toContainText('Implicit clustered key');
    await expect(index).toContainText('Column 1');
    await expect(page.getByTestId('withheld-index-explanation')).toContainText(
      'Why another covering index is unnecessary',
    );

    await expect(page.getByTestId('validation-checklist')).toContainText(
      'Compare multisets, metadata and declared ordering with duplicates and NULLs.',
    );
    await expect(page.getByRole('button', { name: /execute|deploy/i })).toHaveCount(0);

    await page.getByRole('button', { name: /Copy advisory SQL/i }).click();
    await expect(page.getByRole('button', { name: /Copied/i })).toBeVisible();
    await expect(page.getByText(/Advisory snippet copied/i)).toBeVisible();
    const clipboard = await page.evaluate(() => navigator.clipboard.readText());
    expect(clipboard).toContain('WHERE column 3 >= @startUtc AND column 3 < @endUtc');

    await page.getByRole('link', { name: 'Workload dashboard' }).last().click();
    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByRole('heading', { name: 'Workload dashboard' })).toBeVisible();
  });

  test('opens Q77 review with insufficient evidence and no fabricated rewrite or index', async ({
    page,
  }) => {
    await page.goto('/');
    await page.getByTestId('query-row-77').getByRole('link', { name: 'Review' }).click();

    await expect(page).toHaveURL(/\/queries\/77$/);
    await expect(page.getByRole('heading', { name: 'Query 77' })).toBeVisible();
    await expect(page.getByTestId('detail-exposure')).toContainText('81.5');
    await expect(page.getByTestId('insufficient-evidence-callout')).toContainText(
      'Diagnostic evidence is insufficient.',
    );
    await expect(page.getByText(/no bound diagnostic features or catalog snapshot/i).first()).toBeVisible();
    await expect(page.getByText('No query text or rewrite pattern available')).toBeVisible();
    await expect(page.getByTestId('advisory-sql-snippet')).toHaveCount(0);
    await expect(page.getByRole('button', { name: /Copy advisory SQL/i })).toHaveCount(0);
    await expect(page.getByTestId('index-analysis-unavailable')).toContainText(
      'Index recommendation withheld — catalog evidence unavailable.',
    );
    await expect(page.getByTestId('existing-index-0')).toHaveCount(0);
    await expect(page.getByTestId('wait-card')).toContainText('Wait capture unavailable');
    await expect(page.getByTestId('wait-card')).toContainText(
      'Missing waits are reported as unavailable, never as zero-filled data.',
    );
    await expect(page.getByTestId('validation-checklist')).toContainText(
      'Capture bound predicate features, predicate column type and UTC date semantics.',
    );
    await expect(page.getByRole('button', { name: /execute|deploy/i })).toHaveCount(0);
  });
});
