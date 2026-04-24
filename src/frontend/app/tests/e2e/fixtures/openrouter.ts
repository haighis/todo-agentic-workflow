// Playwright helper that intercepts OpenRouter chat-completion requests and
// returns a scripted SSE token stream. Keeps E2E tests off the real provider
// so runs don't burn credits and don't depend on network state.

import type { Page } from '@playwright/test'

const DEFAULT_TOKENS = ['Hello', ' ', 'world', '.']

/**
 * Register a route-interception on `page` that responds to any POST against
 * `openrouter.ai/api/v1/chat/completions` with a synthetic SSE token stream.
 *
 * The stream emits one `data:` frame per token and terminates with `data: [DONE]`.
 */
export async function interceptOpenRouter(
  page: Page,
  tokens: string[] = DEFAULT_TOKENS,
): Promise<void> {
  const frames = tokens
    .map((token) => `data: ${JSON.stringify({ choices: [{ delta: { content: token } }] })}\n\n`)
    .join('')
  const body = `${frames}data: [DONE]\n\n`

  await page.route('**/openrouter.ai/api/v1/chat/completions', async (route) => {
    await route.fulfill({
      status: 200,
      headers: {
        'content-type': 'text/event-stream',
        'cache-control': 'no-cache',
      },
      body,
    })
  })
}
