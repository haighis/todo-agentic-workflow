/**
 * Visual regression baselines (plan-008 T46).
 * Update Linux snapshots (CI-friendly):
 *   docker run --rm -v "$PWD:/work" -w /work/src/frontend/app \
 *     mcr.microsoft.com/playwright:v1.59.1-jammy \
 *     bash -lc "npm ci && npm run build && npx playwright install chromium && npx playwright test tests/e2e/visual-baseline.spec.ts --update-snapshots"
 */
import { expect, test } from '@playwright/test'

import { installAuthenticatedApiMocks } from './fixtures/installApiMocks'

test.describe('visual baselines', () => {
  test.beforeEach(async ({ page }) => {
    await installAuthenticatedApiMocks(page)
  })

  test('today desktop', async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 900 })
    await page.goto('/today', { waitUntil: 'load' })
    await expect(page).toHaveScreenshot('today-desktop.png', {
      fullPage: true,
      maxDiffPixelRatio: 0.02,
      timeout: 60_000,
    })
  })

  test('today mobile', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 820 })
    await page.goto('/today', { waitUntil: 'load' })
    await expect(page).toHaveScreenshot('today-mobile.png', {
      fullPage: true,
      maxDiffPixelRatio: 0.02,
      timeout: 60_000,
    })
  })

  test('review desktop', async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 900 })
    await page.goto('/review', { waitUntil: 'load' })
    await expect(page).toHaveScreenshot('review-desktop.png', {
      fullPage: true,
      maxDiffPixelRatio: 0.02,
      timeout: 60_000,
    })
  })
})
