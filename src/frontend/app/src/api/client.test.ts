import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

import { ApiError, AUTH_UNAUTHORIZED_EVENT, apiFetch, clearSessionAntiforgery } from './client'

type MockFetch = ReturnType<typeof vi.fn>

function jsonResponse(status: number, body: unknown, contentType = 'application/json'): Response {
  return new Response(typeof body === 'string' ? body : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': contentType },
  })
}

describe('apiFetch', () => {
  let originalFetch: typeof fetch
  let mockFetch: MockFetch

  beforeEach(() => {
    clearSessionAntiforgery()
    originalFetch = globalThis.fetch
    mockFetch = vi.fn()
    globalThis.fetch = mockFetch as unknown as typeof fetch
  })

  afterEach(() => {
    globalThis.fetch = originalFetch
    vi.restoreAllMocks()
  })

  it('serialises plain object bodies as JSON and sets the content-type header', async () => {
    mockFetch
      .mockResolvedValueOnce(jsonResponse(200, { requestToken: 'test-csrf' }))
      .mockResolvedValueOnce(jsonResponse(200, { ok: true }))

    await apiFetch<{ ok: boolean }>('/api/v1/todos', {
      method: 'POST',
      body: { title: 'Buy milk' },
    })

    expect(mockFetch).toHaveBeenCalledTimes(2)
    const init = mockFetch.mock.calls[1]![1] as RequestInit
    const headers = init.headers as Headers
    expect(headers.get('Content-Type')).toBe('application/json')
    expect(headers.get('Accept')).toBe('application/json')
    expect(init.body).toBe(JSON.stringify({ title: 'Buy milk' }))
    expect(init.credentials).toBe('include')
    expect((init.headers as Headers).get('RequestVerificationToken')).toBe('test-csrf')
  })

  it('parses application/problem+json into a typed ApiError', async () => {
    const problem = {
      type: 'https://violet.app/problems/validation',
      title: 'Validation failed',
      status: 422,
      detail: 'title cannot be empty',
      instance: '/api/v1/todos',
      traceId: '00-trace-01',
      errors: { title: ['required'] },
    }
    mockFetch
      .mockResolvedValueOnce(jsonResponse(200, { requestToken: 'test-csrf' }))
      .mockResolvedValueOnce(jsonResponse(422, problem, 'application/problem+json'))

    let caught: unknown
    try {
      await apiFetch('/api/v1/todos', { method: 'POST', body: {} })
    } catch (err) {
      caught = err
    }

    expect(caught).toBeInstanceOf(ApiError)
    const apiErr = caught as ApiError
    expect(apiErr.status).toBe(422)
    expect(apiErr.title).toBe('Validation failed')
    expect(apiErr.detail).toBe('title cannot be empty')
    expect(apiErr.traceId).toBe('00-trace-01')
    expect(apiErr.errors?.title?.[0]).toBe('required')
  })

  it('dispatches the auth:unauthorized event on a 401', async () => {
    mockFetch.mockResolvedValueOnce(jsonResponse(401, { title: 'Unauthorized', status: 401 }))

    const handler = vi.fn()
    window.addEventListener(AUTH_UNAUTHORIZED_EVENT, handler)

    await expect(apiFetch('/api/v1/me')).rejects.toBeInstanceOf(ApiError)
    expect(handler).toHaveBeenCalledTimes(1)

    window.removeEventListener(AUTH_UNAUTHORIZED_EVENT, handler)
  })

  it('returns null for empty bodies (e.g. 204 No Content)', async () => {
    mockFetch
      .mockResolvedValueOnce(jsonResponse(200, { requestToken: 'test-csrf' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))

    const result = await apiFetch<null>('/api/v1/todos/abc', { method: 'DELETE' })
    expect(result).toBeNull()
  })

  it('does not double-stringify when the caller passes a JSON string', async () => {
    mockFetch
      .mockResolvedValueOnce(jsonResponse(200, { requestToken: 'test-csrf' }))
      .mockResolvedValueOnce(jsonResponse(200, { ok: true }))
    const raw = JSON.stringify({ already: 'serialised' })

    await apiFetch('/api/v1/todos', { method: 'POST', body: raw })

    const init = mockFetch.mock.calls[1]![1] as RequestInit
    expect(init.body).toBe(raw)
    // Caller passed a string body; we don't auto-set content-type for it.
    const headers = init.headers as Headers
    expect(headers.get('Content-Type')).toBeNull()
  })
})
