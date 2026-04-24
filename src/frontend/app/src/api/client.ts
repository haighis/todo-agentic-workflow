/**
 * Fetch wrapper for the Violet backend (plan-008 Phase 2).
 *
 * Responsibilities:
 *   - Always send `credentials: 'include'` so the auth cookie rides along
 *     (ADR-006 / ADR-008).
 *   - Default to `application/json` for both Accept and outgoing bodies,
 *     auto-stringifying plain objects.
 *   - Parse `application/problem+json` (RFC 7807) error bodies into a typed
 *     `ApiError` object; non-JSON errors degrade gracefully.
 *   - On 401, dispatch a global `auth:unauthorized` event so a Pinia store
 *     can clear session state without every call site needing to know.
 *
 * The full Axios-style interceptor chain (correlation id, idempotency key,
 * retry policy with jitter) is plan-008 Phase 3 work — kept out of Sprint 4
 * to ship the seam first.
 */

import { env } from '../config/env'

export interface ProblemDetailsBody {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  traceId?: string
  errors?: Record<string, string[]>
  // Tolerate arbitrary extension members — RFC 7807 allows them.
  [key: string]: unknown
}

export class ApiError extends Error {
  public readonly status: number
  public readonly body: unknown
  public readonly type?: string
  public readonly title?: string
  public readonly detail?: string
  public readonly instance?: string
  public readonly traceId?: string
  public readonly errors?: Record<string, string[]>

  constructor(status: number, body: unknown, message?: string) {
    const problem = isProblemDetails(body) ? body : undefined
    super(message ?? problem?.title ?? `API request failed with status ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.body = body
    if (problem) {
      this.type = problem.type
      this.title = problem.title
      this.detail = problem.detail
      this.instance = problem.instance
      this.traceId = typeof problem.traceId === 'string' ? problem.traceId : undefined
      this.errors = problem.errors
    }
  }
}

function isProblemDetails(value: unknown): value is ProblemDetailsBody {
  return (
    typeof value === 'object' &&
    value !== null &&
    // Detect by shape — at least one ProblemDetails-shaped field.
    ('title' in value || 'detail' in value || 'type' in value || 'status' in value)
  )
}

/** Custom event type dispatched on a 401. Stores listen and clear session state. */
export const AUTH_UNAUTHORIZED_EVENT = 'auth:unauthorized'

/** Must match the API antiforgery header (see `Program.cs` / `AddAntiforgery`). */
const CSRF_HEADER = 'RequestVerificationToken'
const CSRF_MINT_PATH = '/api/v1/auth/antiforgery'

let csrfRequestToken: string | null = null
let inflightCsrf: Promise<string> | null = null

function clearAntiforgeryState(): void {
  csrfRequestToken = null
  inflightCsrf = null
}

/** Call after sign-out and when a 401 is handled so the next session mints a fresh token. */
export function clearSessionAntiforgery(): void {
  clearAntiforgeryState()
}

function dispatchUnauthorized(): void {
  clearSessionAntiforgery()
  if (typeof window === 'undefined') return
  window.dispatchEvent(new CustomEvent(AUTH_UNAUTHORIZED_EVENT))
}

async function ensureRequestVerificationToken(): Promise<string> {
  if (csrfRequestToken) return csrfRequestToken
  if (inflightCsrf) return inflightCsrf
  inflightCsrf = (async () => {
    const res = await fetch(resolveUrl(CSRF_MINT_PATH), {
      method: 'GET',
      credentials: 'include',
      headers: { Accept: 'application/json' },
    })
    const raw = await res.text()
    let parsed: unknown
    if (raw.length > 0) {
      try {
        parsed = JSON.parse(raw) as unknown
      } catch {
        parsed = raw
      }
    } else {
      parsed = null
    }
    if (!res.ok) {
      throw new ApiError(res.status, parsed)
    }
    const token = (parsed as { requestToken?: string } | null)?.requestToken
    if (typeof token !== 'string' || token.length === 0) {
      throw new Error('CSRF: /api/v1/auth/antiforgery returned no requestToken')
    }
    csrfRequestToken = token
    return token
  })()
  try {
    return await inflightCsrf
  } finally {
    inflightCsrf = null
  }
}

/**
 * Fetches a CSRF request token (GET /api/v1/auth/antiforgery) and caches it for
 * `apiFetch`. No-op on failure (e.g. 401) — mutating calls will surface errors.
 */
export async function primeRequestVerificationForSession(): Promise<void> {
  try {
    await ensureRequestVerificationToken()
  } catch {
    // ignored — session may be anonymous
  }
}

function methodNeedsCsrf(method: string | undefined): boolean {
  const m = (method ?? 'GET').toUpperCase()
  return !['GET', 'HEAD', 'OPTIONS', 'TRACE'].includes(m)
}

/**
 * Plain object → JSON-encoded automatically. Strings, FormData, Blob, and
 * other native body types pass through untouched. Pass `null`/`undefined`
 * to omit the body.
 *
 * Typed loosely as `unknown` so call sites can pass interface-typed DTOs
 * without satisfying a `Record<string, unknown>` index signature.
 */
export interface ApiFetchOptions extends Omit<RequestInit, 'body'> {
  body?: unknown
}

/** When `VITE_API_BASE_URL` is `http://…/api/v1`, browser requests must use that origin — not the Vite dev server — unless the user relies on the dev proxy. */
function isAbsoluteApiBase(): boolean {
  return env.apiBaseUrl.startsWith('http://') || env.apiBaseUrl.startsWith('https://')
}

function isBackendRoutedPath(path: string): boolean {
  return (
    path.startsWith('/api/') ||
    path.startsWith('/auth/') ||
    path.startsWith('/internal/') ||
    path.startsWith('/signin-')
  )
}

function resolveUrl(path: string): string {
  // Absolute URLs and protocol-relative URLs pass through unchanged so callers
  // can hit the agent on a different origin if needed.
  if (/^https?:\/\//i.test(path) || path.startsWith('//')) return path
  // If the path already starts with the configured base prefix, don't double it.
  if (path.startsWith(env.apiBaseUrl)) return path
  if (isAbsoluteApiBase() && isBackendRoutedPath(path)) {
    return `${new URL(env.apiBaseUrl).origin}${path}`
  }
  if (path.startsWith('/')) return path
  return `${env.apiBaseUrl}/${path}`
}

function serializeBody(body: unknown): {
  body: BodyInit | null | undefined
  contentType: string | null
} {
  if (body === null || body === undefined) return { body: null, contentType: null }
  if (typeof body === 'string') return { body, contentType: null }
  if (typeof FormData !== 'undefined' && body instanceof FormData) {
    return { body, contentType: null } // browser sets multipart boundary
  }
  if (typeof Blob !== 'undefined' && body instanceof Blob) return { body, contentType: null }
  if (typeof URLSearchParams !== 'undefined' && body instanceof URLSearchParams) {
    return { body, contentType: 'application/x-www-form-urlencoded' }
  }
  if (typeof ArrayBuffer !== 'undefined' && body instanceof ArrayBuffer) {
    return { body, contentType: null }
  }
  // Plain object / array → JSON.
  return { body: JSON.stringify(body), contentType: 'application/json' }
}

export async function apiFetch<T>(path: string, init: ApiFetchOptions = {}): Promise<T> {
  const { body: rawBody, headers: rawHeaders, ...rest } = init
  const { body, contentType } = serializeBody(rawBody)

  const headers = new Headers(rawHeaders ?? {})
  if (!headers.has('Accept')) headers.set('Accept', 'application/json')
  if (contentType && !headers.has('Content-Type')) headers.set('Content-Type', contentType)

  if (methodNeedsCsrf(init.method) && !headers.has(CSRF_HEADER)) {
    const token = await ensureRequestVerificationToken()
    headers.set(CSRF_HEADER, token)
  }

  const response = await fetch(resolveUrl(path), {
    ...rest,
    body: body ?? null,
    credentials: 'include',
    headers,
  })

  if (response.status === 401) {
    dispatchUnauthorized()
  }

  // Handle empty bodies (204 No Content, etc.) up front — `text()` on a
  // null-body response returns '' but `JSON.parse('')` throws.
  const raw = await response.text()
  let parsed: unknown = null
  if (raw.length > 0) {
    try {
      parsed = JSON.parse(raw)
    } catch {
      parsed = raw
    }
  }

  if (!response.ok) {
    throw new ApiError(response.status, parsed)
  }

  return parsed as T
}
