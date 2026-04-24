/**
 * Stub authenticated API responses for Playwright so shell routes render
 * without docker-compose (plan-008 Phase 6 / T43).
 */
import type { Page } from '@playwright/test'

function paged<T>(items: T[]) {
  return {
    items,
    page: 1,
    pageSize: Math.max(items.length, 1),
    totalCount: items.length,
    nextCursor: null,
  }
}

const USER_ID = '11111111-1111-1111-1111-111111111111'
const LIST_ID = '22222222-2222-2222-2222-222222222222'
const GOAL_ID = '33333333-3333-3333-3333-333333333333'

export async function installAuthenticatedApiMocks(page: Page): Promise<void> {
  const now = new Date().toISOString()
  const user = {
    id: USER_ID,
    displayName: 'Playwright User',
    email: 'pw@violet.test',
    ianaTimeZone: 'UTC',
    externalIdentities: [] as Array<{ provider: string; subject: string }>,
    createdAt: now,
    updatedAt: now,
  }

  await page.route('**/api/v1/auth/whoami', (route) =>
    route.fulfill({ status: 200, json: user }),
  )

  await page.route('**/api/v1/me', (route) =>
    route.fulfill({
      status: 200,
      json: user,
    }),
  )

  await page.route('**/api/v1/lists**', (route) =>
    route.fulfill({
      status: 200,
      json: paged([
        {
          id: LIST_ID,
          ownerId: USER_ID,
          name: 'Groceries',
          description: null,
          colorHex: null,
          createdAt: now,
          updatedAt: now,
        },
      ]),
    }),
  )

  await page.route('**/api/v1/goals/**', (route) => {
    if (route.request().method() !== 'GET') return route.continue()
    const pathname = new URL(route.request().url()).pathname
    const last = pathname.split('/').filter(Boolean).pop() ?? ''
    if (/^[a-f0-9-]{36}$/i.test(last)) {
      return route.fulfill({
        status: 200,
        json: {
          id: last,
          ownerId: USER_ID,
          title: 'Ship Violet',
          description: null,
          targetDate: null,
          status: 'Active',
          lastDecomposedAt: null,
          createdAt: now,
          updatedAt: now,
        },
      })
    }
    return route.fulfill({
      status: 200,
      json: paged([
        {
          id: GOAL_ID,
          ownerId: USER_ID,
          title: 'Ship Violet',
          description: null,
          targetDate: null,
          status: 'Active',
          lastDecomposedAt: null,
          createdAt: now,
          updatedAt: now,
        },
      ]),
    })
  })

  await page.route('**/api/v1/todos**', (route) =>
    route.fulfill({
      status: 200,
      json: paged([]),
    }),
  )

  await page.route('**/api/v1/today', (route) =>
    route.fulfill({
      status: 200,
      json: { overdue: [], dueToday: [] },
    }),
  )

  await page.route('**/api/v1/conversations**', async (route) => {
    const method = route.request().method()
    if (method === 'POST') {
      return route.fulfill({
        status: 201,
        json: {
          id: '44444444-4444-4444-4444-444444444444',
          ownerId: USER_ID,
          type: 'WeeklyReview',
          startedAt: now,
          lastMessageAt: now,
          summary: null,
          createdAt: now,
          updatedAt: now,
        },
      })
    }
    return route.fulfill({
      status: 200,
      json: paged([]),
    })
  })

  await page.route('**/api/v1/notification-preferences**', (route) =>
    route.fulfill({
      status: 200,
      json: {
        id: 'pref-1',
        ownerId: USER_ID,
        channelBindings: [
          {
            id: 'cb-email',
            notificationPreferenceId: 'pref-1',
            channel: 'Email',
            isEnabled: true,
            address: 'pw@violet.test',
            quietHoursStartLocal: null,
            quietHoursEndLocal: null,
            dailyCap: 10,
          },
        ],
        createdAt: now,
        updatedAt: now,
      },
    }),
  )

  await page.route('**/api/v1/scheduled-jobs**', (route) =>
    route.fulfill({ status: 200, json: paged([]) }),
  )
}

export { LIST_ID, GOAL_ID }
