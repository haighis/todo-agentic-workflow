// Mock Service Worker handlers shared across Vitest unit + component tests.
//
// Tests opt-in by importing `setupTestServer()` and calling `server.listen()`
// inside their own `beforeAll` — nothing auto-starts globally.

import { http, HttpResponse } from 'msw'
import { setupServer, type SetupServer } from 'msw/node'

import * as factories from './factories'

function paged<T>(items: T[]) {
  return {
    items,
    page: 1,
    pageSize: Math.max(items.length, 1),
    totalCount: items.length,
    nextCursor: null,
  }
}

/** Default handlers covering the read-side endpoints the app hits on first load. */
export const defaultHandlers = [
  http.get('/api/v1/me', () => HttpResponse.json(factories.user())),

  http.get('/api/v1/lists', () =>
    HttpResponse.json(paged([factories.todoList(), factories.todoList()])),
  ),

  http.get('/api/v1/goals', () => HttpResponse.json(paged([factories.goal(), factories.goal()]))),

  http.get('/api/v1/todos', () =>
    HttpResponse.json(paged([factories.todo(), factories.todo(), factories.todo()])),
  ),

  http.get('/api/v1/today', () =>
    HttpResponse.json({
      overdue: [factories.todo({ isCompleted: false })],
      dueToday: [factories.todo(), factories.todo()],
    }),
  ),

  http.get('/api/v1/conversations', () =>
    HttpResponse.json(paged([factories.conversationSummary({ type: 'WeeklyReview' })])),
  ),

  http.post('/api/v1/conversations', () =>
    HttpResponse.json(factories.conversation(), { status: 201 }),
  ),
]

/**
 * Build a MSW `SetupServer` preloaded with `defaultHandlers`. Callers wire
 * `listen() / resetHandlers() / close()` into their own Vitest hooks.
 */
export function setupTestServer(): SetupServer {
  return setupServer(...defaultHandlers)
}
