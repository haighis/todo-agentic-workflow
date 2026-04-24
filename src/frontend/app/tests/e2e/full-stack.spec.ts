/**
 * Full-stack E2E (plan-008 T44) — targets docker-compose (default http://localhost:18080).
 *
 * Prereqs:
 *   - Stack up with E2E auth bypass (no hosts file required):
 *       docker compose -f deploy/docker/docker-compose.yml \
 *         -f deploy/docker/docker-compose.e2e.yml up -d --build
 *   - OPENROUTER_API_KEY optional (agent chat); bypass works without it.
 */
import { expect, test } from '@playwright/test'

const fullStack = !!process.env.E2E_FULL_STACK

test.describe('full stack (docker-compose)', () => {
  test.skip(!fullStack, 'set E2E_FULL_STACK=1 with compose up')

  test('redirects / to Today', async ({ page }) => {
    await page.goto('/')
    await page.waitForURL(/\/today$/, { timeout: 30_000 })
    await expect(page.locator('h1.visually-hidden')).toHaveText('Today')
  })

  test('Today shows empty state or sections', async ({ page }) => {
    await page.goto('/today')
    await page.waitForLoadState('load')
    const empty = page.getByText(/quiet one/i)
    const overdue = page.getByRole('heading', { name: 'Overdue', exact: true })
    await expect(empty.or(overdue)).toBeVisible({ timeout: 30_000 })
  })

  test('inbox route renders shell', async ({ page }) => {
    await page.goto('/lists/inbox')
    await page.waitForLoadState('load')
    await expect(page.locator('.desk-side')).toBeVisible({ timeout: 30_000 })
  })

  test('chat composer is present', async ({ page }) => {
    await page.goto('/today')
    await page.waitForLoadState('load')
    await expect(page.locator('.desk-composer textarea')).toBeVisible({
      timeout: 30_000,
    })
  })
})
