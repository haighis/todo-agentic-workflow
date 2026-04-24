// SSE chat streaming composable (plan-008 Phase 2 / T32 seam).
//
// `EventSource` doesn't support POST, so we open a `fetch` against
// `POST /api/v1/conversations/:id/messages`, read the response body as a
// stream, and parse the SSE framing (`event:`, `data:`, blank-line
// boundary) by hand.
//
// The full optimistic-UI / cache-invalidation orchestration is Sprint 5
// (T32 in plan-008). This composable owns the transport + reactive state;
// callers compose it into their views.

import { useQueryClient } from '@tanstack/vue-query'
import { reactive, ref, type Ref } from 'vue'

import { ApiError } from '../api/client'
import { env } from '../config/env'
import type { ToolCall } from '../api/types'

import { invalidateQueriesForAgentTool } from './invalidateQueriesForAgentTool'

export type ChatStreamEvent =
  | { event: 'token'; data: string }
  | { event: 'tool_call'; data: ToolCall }
  | { event: 'tool_result'; data: ToolCall }
  | { event: 'done'; data?: unknown }
  | { event: 'error'; data: { message?: string; status?: number } }
  | { event: string; data: unknown } // fall-through for unknown events

export interface SendOptions {
  language?: string
  /** Externally-supplied AbortController so callers can cancel from outside. */
  signal?: AbortSignal
}

export interface UseChatStreamReturn {
  isStreaming: Ref<boolean>
  tokens: Ref<string[]>
  toolCalls: Ref<ToolCall[]>
  error: Ref<ApiError | null>
  /** Concatenated transcript so far — derived from `tokens`. */
  send: (conversationId: string, content: string, options?: SendOptions) => Promise<void>
  cancel: () => void
  reset: () => void
}

/**
 * Parse a single SSE block (text between two blank lines).
 *
 * Format per the WHATWG spec:
 *   event: <name>\n
 *   data: <line1>\n
 *   data: <line2>\n
 *   \n
 *
 * Multiple `data:` lines join with `\n`. A block with no `event:` defaults
 * to `'message'`.
 */
export function parseSseBlock(block: string): { event: string; data: string } | null {
  const lines = block.split('\n')
  let event = 'message'
  const dataLines: string[] = []
  for (const rawLine of lines) {
    const line = rawLine.replace(/\r$/, '')
    if (!line || line.startsWith(':')) continue // comments + blank
    const idx = line.indexOf(':')
    const field = idx === -1 ? line : line.slice(0, idx)
    const value = idx === -1 ? '' : line.slice(idx + 1).replace(/^ /, '')
    if (field === 'event') event = value
    else if (field === 'data') dataLines.push(value)
    // `id:` and `retry:` are ignored — we don't reconnect, and the cookie
    // session is sufficient correlation.
  }
  if (dataLines.length === 0 && event === 'message') return null
  return { event, data: dataLines.join('\n') }
}

function tryParseJson(raw: string): unknown {
  try {
    return JSON.parse(raw)
  } catch {
    return raw
  }
}

/** Wire format per docs/sse-chat-contract.md: `data` is `{ "delta": string }`. */
function parseTokenSseData(raw: string): string {
  const parsed = tryParseJson(raw)
  if (typeof parsed === 'object' && parsed !== null && 'delta' in parsed) {
    const d = (parsed as { delta?: unknown }).delta
    if (typeof d === 'string') return d
  }
  if (typeof parsed === 'string') return parsed
  return raw
}

export function useChatStream(): UseChatStreamReturn {
  const queryClient = useQueryClient()
  const isStreaming = ref(false)
  const tokens = ref<string[]>([])
  const toolCalls = ref<ToolCall[]>([])
  const error = ref<ApiError | null>(null)

  // Internal abort controller for the in-flight stream. We expose `cancel()`
  // rather than the controller itself so callers don't accidentally abort
  // a future stream that reuses the slot.
  const ctrlRef: { current: AbortController | null } = reactive({ current: null })

  function reset(): void {
    tokens.value = []
    toolCalls.value = []
    error.value = null
  }

  function cancel(): void {
    if (ctrlRef.current) {
      ctrlRef.current.abort()
      ctrlRef.current = null
    }
    isStreaming.value = false
  }

  function applyEvent(parsed: ChatStreamEvent): void {
    switch (parsed.event) {
      case 'token': {
        const piece = typeof parsed.data === 'string' ? parsed.data : String(parsed.data)
        tokens.value = [...tokens.value, piece]
        break
      }
      case 'tool_call': {
        const tc = parsed.data as ToolCall
        toolCalls.value = [...toolCalls.value, tc]
        break
      }
      case 'tool_result': {
        const raw = parsed.data as Partial<ToolCall> & { id: string; ok?: boolean; name?: string }
        const merged = toolCalls.value.map((existing) => {
          if (existing.id !== raw.id) {
            return existing
          }
          const next: ToolCall = {
            ...existing,
            ...raw,
            name: (raw.name ?? existing.name) as string,
            status: raw.ok === true ? 'success' : raw.ok === false ? 'error' : existing.status,
          }
          return next
        })
        toolCalls.value = merged
        if (raw.ok === true) {
          const n = (raw.name ?? merged.find((t) => t.id === raw.id)?.name ?? '').trim()
          if (n) {
            invalidateQueriesForAgentTool(queryClient, n, { ok: true })
          }
        }
        break
      }
      case 'error': {
        const payload = (parsed.data ?? {}) as { message?: string; status?: number }
        error.value = new ApiError(payload.status ?? 500, payload, payload.message)
        break
      }
      // 'done' is handled by the caller of `send()` — it just resolves.
      default:
        break
    }
  }

  async function send(
    conversationId: string,
    content: string,
    options: SendOptions = {},
  ): Promise<void> {
    if (isStreaming.value) cancel()
    reset()

    const controller = new AbortController()
    ctrlRef.current = controller
    isStreaming.value = true

    // Fan in an external signal if provided.
    if (options.signal) {
      const external = options.signal
      if (external.aborted) controller.abort()
      else external.addEventListener('abort', () => controller.abort(), { once: true })
    }

    const url = `${env.agentBaseUrl}/conversations/${encodeURIComponent(conversationId)}/messages`

    try {
      const response = await fetch(url, {
        method: 'POST',
        credentials: 'include',
        headers: {
          Accept: 'text/event-stream',
          'Content-Type': 'application/json',
        },
        body: JSON.stringify({ content, language: options.language }),
        signal: controller.signal,
      })

      if (!response.ok) {
        const text = await response.text().catch(() => '')
        let body: unknown = text
        try {
          body = JSON.parse(text)
        } catch {
          /* keep raw text */
        }
        throw new ApiError(response.status, body)
      }

      const body = response.body
      if (!body) {
        throw new ApiError(0, null, 'Response body is empty (cannot stream)')
      }

      const reader = body.getReader()
      const decoder = new TextDecoder('utf-8')
      let buffer = ''

      // Read until 'done' or the stream closes.

      while (true) {
        const { value, done } = await reader.read()
        if (done) break
        buffer += decoder.decode(value, { stream: true })

        // SSE blocks are separated by a blank line — '\n\n' (or '\r\n\r\n').
        let boundary = buffer.search(/\r?\n\r?\n/)
        while (boundary !== -1) {
          const rawBlock = buffer.slice(0, boundary)
          buffer = buffer.slice(boundary + (buffer[boundary] === '\r' ? 4 : 2))
          const parsedBlock = parseSseBlock(rawBlock)
          if (parsedBlock) {
            const evt: ChatStreamEvent = {
              event: parsedBlock.event,
              data:
                parsedBlock.event === 'token'
                  ? parseTokenSseData(parsedBlock.data)
                  : (tryParseJson(parsedBlock.data) as never),
            }
            applyEvent(evt)
            if (parsedBlock.event === 'done') {
              cancel()
              return
            }
            if (parsedBlock.event === 'error') {
              cancel()
              return
            }
          }
          boundary = buffer.search(/\r?\n\r?\n/)
        }
      }
    } catch (err) {
      if ((err as { name?: string })?.name === 'AbortError') {
        // Cancellation is not an error — the caller asked for it.
        return
      }
      if (err instanceof ApiError) {
        error.value = err
      } else if (err instanceof Error) {
        error.value = new ApiError(0, null, err.message)
      } else {
        error.value = new ApiError(0, null, 'Unknown chat-stream error')
      }
    } finally {
      isStreaming.value = false
      ctrlRef.current = null
    }
  }

  return {
    isStreaming,
    tokens,
    toolCalls,
    error,
    send,
    cancel,
    reset,
  }
}
