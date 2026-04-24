import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'

import { GOAL_ID, LIST_ID, installAuthenticatedApiMocks } from './fixtures/installApiMocks'

test.describe('public routes', () => {
  test('dev landing has no axe violations', async ({ page }) => {
    await page.goto('/dev/home')
    const results = await new AxeBuilder({ page }).analyze()
    expect(results.violations).toEqual([])
  })

  test('login error shell has no axe violations', async ({ page }) => {
    await page.goto('/login/error?title=Access%20denied&detail=Try%20again')
    const results = await new AxeBuilder({ page }).analyze()
    expect(results.violations).toEqual([])
  })
})

test.describe('authenticated shell (mocked API)', () => {
  test.beforeEach(async ({ page }) => {
    await installAuthenticatedApiMocks(page)
  })

  const paths = [
    '/today',
    '/review',
    `/lists/${LIST_ID}`,
    '/lists/inbox',
    `/goals/${GOAL_ID}`,
    '/reach',
    '/settings/profile',
    '/settings/notifications',
  ]

  for (const path of paths) {
    test(`axe ${path}`, async ({ page }) => {
      await page.goto(path, { waitUntil: 'load' })
      const results = await new AxeBuilder({ page }).analyze()
      expect(results.violations).toEqual([])
    })
  }

  test('axe unknown path (not found)', async ({ page }) => {
    await page.goto('/route-that-does-not-exist-404')
    const results = await new AxeBuilder({ page }).analyze()
    expect(results.violations).toEqual([])
  })
})
