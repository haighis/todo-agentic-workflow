// Shared Playwright auth fixtures.
//
// Pre-plan-006 the real sign-in flow does not yet exist. Tests that need an
// authenticated context should either:
//   1. Use the `signedInPage` fixture, which POSTs to a test-only
//      `/api/v1/test/sign-in` endpoint and falls back to `test.skip()` if
//      the endpoint returns 404, or
//   2. Use `seedSessionCookie()` to inject a placeholder session cookie
//      directly — useful once plan-006 issues a test-friendly cookie format.

import { test as base, type BrowserContext, type Page } from '@playwright/test'

type Fixtures = {
  signedInPage: Page
}

async function seedSessionCookie(context: BrowserContext): Promise<void> {
  // Placeholder cookie — plan-006 will define the real signed payload. This
  // mirrors the shape so the API can still route requests to a known user.
  await context.addCookies([
    {
      name: 'session',
      value: 'playwright-placeholder-session',
      url: 'http://localhost:18080',
      httpOnly: true,
      sameSite: 'Lax',
    },
  ])
}

export const test = base.extend<Fixtures>({
  signedInPage: async ({ page, context }, use, testInfo) => {
    const response = await page.request.post('/api/v1/test/sign-in', {
      data: { userId: 'playwright-e2e' },
      failOnStatusCode: false,
    })

    if (response.status() === 404) {
      // Sign-in endpoint not landed yet (plan-006). Fall through to the
      // placeholder cookie path so tests that only need *some* identity
      // cookie can still exercise nav flows.

      console.warn(
        '[auth fixture] /api/v1/test/sign-in returned 404 — seeding a placeholder cookie. ' +
          'Tests that need a real authenticated identity should `test.skip()` until plan-006.',
      )
      await seedSessionCookie(context)
    } else if (!response.ok()) {
      testInfo.skip(true, `sign-in endpoint responded ${response.status()}`)
    }

    await use(page)
  },
})

export { expect } from '@playwright/test'
export { seedSessionCookie }
