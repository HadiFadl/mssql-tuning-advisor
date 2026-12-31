import { mkdirSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { expect, test } from '@playwright/test';

const fixture = process.env.ADVISOR_FIXTURE ?? 'raw';
const screenshotDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../docs/screenshots');

test.describe('@screenshots documentation screenshots', () => {
  test.skip(fixture !== 'raw', 'Screenshots are captured from the raw fixture run only.');

  test.beforeAll(() => {
    mkdirSync(screenshotDir, { recursive: true });
  });

  test('capture dashboard and Q42/Q77 reviews', async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });

    await page.goto('/');
    await expect(page.getByTestId('query-row-42')).toBeVisible();
    await page.screenshot({ path: path.join(screenshotDir, 'dashboard.png'), fullPage: true });

    await page.goto('/queries/42');
    await expect(page.getByTestId('withheld-index-explanation')).toBeVisible();
    await page.screenshot({ path: path.join(screenshotDir, 'q42-detail.png'), fullPage: true });

    await page.goto('/queries/77');
    await expect(page.getByTestId('insufficient-evidence-callout')).toBeVisible();
    await page.screenshot({ path: path.join(screenshotDir, 'q77-detail.png'), fullPage: true });

    await page.setViewportSize({ width: 768, height: 1024 });
    await page.goto('/');
    await expect(page.getByTestId('query-row-42')).toBeVisible();
    await page.screenshot({
      path: path.join(screenshotDir, 'dashboard-tablet.png'),
      fullPage: true,
    });
  });
});
