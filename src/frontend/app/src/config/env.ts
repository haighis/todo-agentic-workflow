// Typed environment reader (plan-008 Phase 1).
//
// Vite exposes env vars at `import.meta.env` and string-replaces them at
// build time. Centralising the reads here means components never reach into
// `import.meta.env` directly — easier to mock in tests, easier to grep for.

export interface AppEnv {
  /** Base URL for the REST API. Defaults to /api/v1 (same-origin via the dev proxy). */
  apiBaseUrl: string
  /** Base URL for the agent (chat / SSE). Defaults to /api/v1 — agent shares the API origin in v1. */
  agentBaseUrl: string
  /** When `1`, enable the dev-only Tweaks panel + showcase route. */
  showTweaks: boolean
}

function asString(value: unknown, fallback: string): string {
  return typeof value === 'string' && value.length > 0 ? value : fallback
}

export function readEnv(): AppEnv {
  const env = import.meta.env as Record<string, string | undefined>
  return {
    apiBaseUrl: asString(env.VITE_API_BASE_URL, '/api/v1'),
    agentBaseUrl: asString(env.VITE_AGENT_BASE_URL, '/api/v1'),
    showTweaks: env.VITE_SHOW_TWEAKS === '1',
  }
}

// Cached singleton so callers can `import { env } from '@/config/env'`.
export const env: AppEnv = readEnv()
