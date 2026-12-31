import { expect, test, type Page } from '@playwright/test';

async function expectNoPageOverflow(page: Page) {
  const overflow = await page.evaluate(() => {
    const documentElement = document.documentElement;
    return {
      scrollWidth: documentElement.scrollWidth,
      clientWidth: documentElement.clientWidth,
    };
  });
  expect(overflow.scrollWidth).toBeLessThanOrEqual(overflow.clientWidth + 1);
}

for (const viewport of [
  { name: 'desktop', width: 1440, height: 900 },
  { name: 'tablet', width: 768, height: 1024 },
]) {
  test(`fits without page overflow at ${viewport.name} width`, async ({ page }) => {
    await page.setViewportSize({ width: viewport.width, height: viewport.height });
    await page.goto('/');
    await expect(page.getByTestId('query-row-42')).toBeVisible();
    await expectNoPageOverflow(page);
    await expect(page.getByRole('table').first()).toBeVisible();

    await page.goto('/queries/42');
    await expect(page.getByRole('heading', { name: 'Query 42' })).toBeVisible();
    await expectNoPageOverflow(page);
    await expect(page.getByTestId('advisory-sql-snippet')).toBeVisible();
    await expect(page.getByTestId('existing-index-0')).toBeVisible();
  });
}

test('supports keyboard navigation, visible focus and activation', async ({ page }) => {
  await page.goto('/');

  await page.keyboard.press('Tab');
  const skipLink = page.getByRole('link', { name: 'Skip to main content' });
  await expect(skipLink).toBeFocused();
  const skipOutline = await skipLink.evaluate((element) => {
    const style = getComputedStyle(element);
    return { width: style.outlineWidth, style: style.outlineStyle };
  });
  expect(skipOutline.style).not.toBe('none');
  expect(parseFloat(skipOutline.width)).toBeGreaterThan(0);

  await page.keyboard.press('Enter');
  await expect(page.locator('#main-content')).toBeFocused();

  await page.keyboard.press('Tab');
  await expect(page.getByLabel('Search queries')).toBeFocused();

  const exposureSort = page.getByRole('columnheader', { name: /Exposure/i }).getByRole('button');
  await exposureSort.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('columnheader', { name: /Exposure/i })).toHaveAttribute(
    'aria-sort',
    'descending',
  );
  const sortOutline = await exposureSort.evaluate((element) => {
    const style = getComputedStyle(element);
    return { width: style.outlineWidth, style: style.outlineStyle };
  });
  expect(sortOutline.style).not.toBe('none');
  expect(parseFloat(sortOutline.width)).toBeGreaterThan(0);

  const query42Link = page.getByRole('link', { name: 'Query 42' });
  await query42Link.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: 'Query 42' })).toBeVisible();

  const checklist = page.getByTestId('validation-checklist');
  const firstCheckbox = checklist.getByRole('checkbox').first();
  await firstCheckbox.focus();
  await page.keyboard.press('Space');
  await expect(firstCheckbox).toBeChecked();
  await expect(checklist).toContainText('1 of 3 reviewed locally');

  const backLink = page.getByRole('link', { name: 'Workload dashboard' }).first();
  await backLink.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: 'Workload dashboard' })).toBeVisible();
});
