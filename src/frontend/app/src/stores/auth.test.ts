import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActivePinia, createPinia } from 'pinia'

import { AUTH_UNAUTHORIZED_EVENT, clearSessionAntiforgery } from '../api/client'
import * as factories from '../test-support/factories'
import { useAuthStore } from './auth'

type MockFetch = ReturnType<typeof vi.fn>

function jsonResponse(status: number, body: unknown): Response {
  return new Response(typeof body === 'string' ? body : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

describe('useAuthStore', () => {
  let originalFetch: typeof fetch
  let mockFetch: MockFetch

  beforeEach(() => {
    clearSessionAntiforgery()
    setActivePinia(createPinia())
    originalFetch = globalThis.fetch
    mockFetch = vi.fn()
    globalThis.fetch = mockFetch as unknown as typeof fetch
  })

  afterEach(() => {
    globalThis.fetch = originalFetch
    vi.restoreAllMocks()
  })

  it('loadSession populates user on success', async () => {
    const fakeUser = factories.user()
    mockFetch
      .mockResolvedValueOnce(jsonResponse(200, fakeUser))
      .mockResolvedValueOnce(jsonResponse(200, { requestToken: 'test-csrf' }))

    const auth = useAuthStore()
    expect(auth.isAuthenticated).toBe(false)
    const result = await auth.loadSession()

    expect(result?.id).toBe(fakeUser.id)
    expect(auth.user?.id).toBe(fakeUser.id)
    expect(auth.isAuthenticated).toBe(true)
    expect(auth.isLoading).toBe(false)
  })

  it('loadSession clears user on 401', async () => {
    mockFetch.mockResolvedValueOnce(jsonResponse(401, { title: 'Unauthorized', status: 401 }))

    const auth = useAuthStore()
    auth.user = factories.user() as typeof auth.user

    const result = await auth.loadSession()
    expect(result).toBeNull()
    expect(auth.user).toBeNull()
    expect(auth.isAuthenticated).toBe(false)
  })

  it('signOut clears local user state even when the server call fails', async () => {
    mockFetch
      .mockResolvedValueOnce(jsonResponse(200, { requestToken: 'test-csrf' }))
      .mockResolvedValueOnce(jsonResponse(500, { title: 'oops' }))

    const auth = useAuthStore()
    auth.user = factories.user() as typeof auth.user

    await auth.signOut()
    expect(auth.user).toBeNull()
  })

  it('clears state when an external auth:unauthorized event is dispatched', async () => {
    const auth = useAuthStore()
    auth.user = factories.user() as typeof auth.user

    window.dispatchEvent(new CustomEvent(AUTH_UNAUTHORIZED_EVENT))
    // Event handler is synchronous — no await needed.
    expect(auth.user).toBeNull()
  })
})
