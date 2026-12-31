import { expect, test } from '@playwright/test';

function errorEnvelope(code: string, message: string, status: number) {
  return {
    status,
    contentType: 'application/json',
    body: JSON.stringify({ error: { code, message, status } }),
  };
}

test.describe('failure, empty and partial states', () => {
  test('shows unavailable service state and recovers on retry', async ({ page }) => {
    let fail = true;
    await page.route('**/v1/**', async (route) => {
      if (fail) {
        await route.abort();
      } else {
        await route.continue();
      }
    });

    await page.goto('/');
    await expect(page.getByTestId('api-unavailable-state')).toContainText(
      'Advisor API unavailable',
    );

    fail = false;
    await page.getByRole('button', { name: /Retry connection/i }).click();
    await expect(page.getByRole('heading', { name: 'Workload dashboard' })).toBeVisible();
    await expect(page.getByTestId('query-row-42')).toBeVisible();
  });

  test('shows demo-disabled state for a structured 404', async ({ page }) => {
    await page.route('**/v1/**', (route) =>
      route.fulfill(
        errorEnvelope('demo_disabled', 'Demo mode is disabled for this service.', 404),
      ),
    );
    await page.goto('/');

    await expect(page.getByTestId('demo-disabled-state')).toContainText('Demo data is disabled');
    await expect(page.getByRole('button', { name: /execute|deploy/i })).toHaveCount(0);
  });

  test('shows an empty workload state without zero-filling', async ({ page }) => {
    await page.route('**/v1/analyses/demo', async (route) => {
      const response = await route.fetch();
      const body = await response.json();
      body.queries = [];
      body.coverage.query_count = 0;
      await route.fulfill({ response, json: body });
    });
    await page.route('**/v1/analyses/demo/findings', async (route) => {
      const response = await route.fetch();
      const body = await response.json();
      body.findings = [];
      body.coverage.query_count = 0;
      body.coverage.finding_count = 0;
      await route.fulfill({ response, json: body });
    });
    await page.goto('/');

    await expect(page.getByTestId('empty-workload-state')).toContainText(
      'No queries in this workload',
    );
    await expect(page.getByText(/Missing metrics are shown as unavailable rather than zero/i)).toBeVisible();
  });

  test('keeps query metrics visible when sub-resources fail', async ({ page }) => {
    await page.route('**/v1/queries/42/history', (route) =>
      route.fulfill(errorEnvelope('internal_error', 'History fixture failed.', 500)),
    );
    await page.route('**/v1/findings/demo-1-q42-1/evidence', (route) =>
      route.fulfill(errorEnvelope('internal_error', 'Evidence fixture failed.', 500)),
    );
    await page.route('**/v1/findings/demo-1-q42-1/recommendation', (route) =>
      route.fulfill(errorEnvelope('internal_error', 'Recommendation fixture failed.', 500)),
    );

    await page.goto('/queries/42');

    await expect(page.getByRole('heading', { name: 'Query 42' })).toBeVisible();
    await expect(page.getByTestId('detail-exposure')).toContainText('18.5');
    await expect(page.getByText(/Interval history unavailable/i)).toBeVisible();
    await expect(page.getByText(/Reasoning and limitations unavailable/i)).toBeVisible();
    await expect(page.getByText(/Recommendation unavailable/i).first()).toBeVisible();
    await expect(page.getByText(/Finding summary/i)).toBeVisible();
  });

  test('shows unknown query, invalid query and unknown route states', async ({ page }) => {
    await page.goto('/queries/999');
    await expect(page.getByTestId('query-not-found-state')).toContainText('Query 999 not found');
    await page.getByRole('link', { name: /Back to workload dashboard/i }).click();
    await expect(page.getByRole('heading', { name: 'Workload dashboard' })).toBeVisible();

    await page.goto('/queries/abc');
    await expect(page.getByTestId('invalid-query-state')).toContainText('Invalid query ID');

    await page.goto('/no-such-page');
    await expect(page.getByTestId('route-not-found-state')).toContainText('Page not found');
  });
});
