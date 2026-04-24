import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'

import { useChatStream, parseSseBlock } from './useChatStream'

const { invalidateQueries } = vi.hoisted(() => ({
  invalidateQueries: vi.fn().mockResolvedValue(undefined),
}))

vi.mock('@tanstack/vue-query', () => ({
  useQueryClient: () => ({ invalidateQueries }),
}))

type MockFetch = ReturnType<typeof vi.fn>

/**
 * Build a Response whose body streams the given chunks one by one. Each
 * chunk is a string (already SSE-framed); the test feeds them with
 * sub-block boundaries to exercise the buffering code.
 */
function streamingResponse(chunks: string[], status = 200): Response {
  const encoder = new TextEncoder()
  const stream = new ReadableStream<Uint8Array>({
    async start(controller) {
      for (const chunk of chunks) {
        controller.enqueue(encoder.encode(chunk))
        // microtask gap so the consumer side gets a chance to buffer.
        await Promise.resolve()
      }
      controller.close()
    },
  })
  return new Response(stream, {
    status,
    headers: { 'Content-Type': 'text/event-stream' },
  })
}

describe('parseSseBlock', () => {
  it('parses a token block with explicit event', () => {
    expect(parseSseBlock('event: token\ndata: {"delta":"hello"}')).toEqual({
      event: 'token',
      data: '{"delta":"hello"}',
    })
  })
  it('joins multiple data lines with a newline', () => {
    expect(parseSseBlock('event: token\ndata: line1\ndata: line2')).toEqual({
      event: 'token',
      data: 'line1\nline2',
    })
  })
  it('ignores comment lines beginning with :', () => {
    expect(parseSseBlock(': keep-alive\nevent: done\ndata: {}')).toEqual({
      event: 'done',
      data: '{}',
    })
  })
})

describe('useChatStream', () => {
  let originalFetch: typeof fetch
  let mockFetch: MockFetch

  beforeEach(() => {
    originalFetch = globalThis.fetch
    mockFetch = vi.fn()
    globalThis.fetch = mockFetch as unknown as typeof fetch
  })

  afterEach(() => {
    globalThis.fetch = originalFetch
    vi.restoreAllMocks()
  })

  it('accumulates token events and records tool calls until done', async () => {
    mockFetch.mockResolvedValueOnce(
      streamingResponse([
        'event: token\ndata: {"delta":"Hello"}\n\n',
        'event: token\ndata: {"delta":" world"}\n\n',
        'event: tool_call\ndata: {"id":"t1","name":"create_todo","status":"pending"}\n\n',
        'event: tool_result\ndata: {"id":"t1","name":"create_todo","ok":true,"summary":"ok"}\n\n',
        'event: done\ndata: {}\n\n',
      ]),
    )

    const stream = useChatStream()
    await stream.send('conv-1', 'Hi')

    expect(stream.tokens.value).toEqual(['Hello', ' world'])
    expect(stream.toolCalls.value).toHaveLength(1)
    expect(stream.toolCalls.value[0]?.status).toBe('success')
    expect(invalidateQueries).toHaveBeenCalled()
    expect(stream.isStreaming.value).toBe(false)
    expect(stream.error.value).toBeNull()
  })

  it('accepts legacy plain-text token data (no JSON envelope)', async () => {
    mockFetch.mockResolvedValueOnce(
      streamingResponse(['event: token\ndata: plain\n\n', 'event: done\ndata: {}\n\n']),
    )

    const stream = useChatStream()
    await stream.send('conv-1', 'Hi')
    expect(stream.tokens.value).toEqual(['plain'])
  })

  it('cancels the in-flight stream when cancel() is called', async () => {
    let aborted = false
    mockFetch.mockImplementationOnce((_url: string, init?: RequestInit) => {
      const signal = init?.signal
      const stream = new ReadableStream<Uint8Array>({
        start(controller) {
          // Keep the stream open until aborted.
          signal?.addEventListener('abort', () => {
            aborted = true
            controller.error(new DOMException('aborted', 'AbortError'))
          })
        },
      })
      return Promise.resolve(
        new Response(stream, { status: 200, headers: { 'Content-Type': 'text/event-stream' } }),
      )
    })

    const stream = useChatStream()
    const sendPromise = stream.send('conv-1', 'Hi')
    await nextTick()
    expect(stream.isStreaming.value).toBe(true)

    stream.cancel()
    await sendPromise
    expect(aborted).toBe(true)
    expect(stream.isStreaming.value).toBe(false)
    // Cancellation isn't an error.
    expect(stream.error.value).toBeNull()
  })

  it('captures an error event into the error ref', async () => {
    mockFetch.mockResolvedValueOnce(
      streamingResponse(['event: error\ndata: {"message":"agent unavailable","status":503}\n\n']),
    )

    const stream = useChatStream()
    await stream.send('conv-1', 'Hi')

    expect(stream.error.value?.status).toBe(503)
    expect(stream.error.value?.message).toBe('agent unavailable')
    expect(stream.isStreaming.value).toBe(false)
  })
})
