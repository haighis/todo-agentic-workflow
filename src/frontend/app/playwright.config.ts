import { defineConfig } from '@playwright/test'

// E2E configuration for Violet's frontend.
//
// - Set `E2E_FULL_STACK=1` to target docker-compose (Traefik `http://localhost:18080` by default).
// - Otherwise Playwright builds + serves `vite preview` on :4173 for smoke + a11y tests.
const fullStack = !!process.env.E2E_FULL_STACK

export default defineConfig({
  testDir: './tests/e2e',
  reporter: 'html',
  expect: {
    toHaveScreenshot: {
      maxDiffPixelRatio: 0.02,
    },
  },
  use: {
    baseURL: fullStack ? 'http://localhost:18080' : 'http://127.0.0.1:4173',
    trace: 'on-first-retry',
  },
  webServer: fullStack
    ? undefined
    : {
        // `npm run test:e2e` runs `vite build` first; this only serves `dist/`.
        command: 'npm run preview:e2e',
        url: 'http://127.0.0.1:4173',
        reuseExistingServer: !process.env.CI,
        timeout: 120_000,
      },
  projects: [
    {
      name: 'chromium',
      use: { browserName: 'chromium' },
    },
  ],
})
