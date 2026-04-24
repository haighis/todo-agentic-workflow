import { expect, test } from '@playwright/test'

// Full-stack smoke: requires docker-compose + `E2E_FULL_STACK=1`. Without it,
// use `accessibility.spec.ts` against `vite preview` instead.
test.skip(!process.env.E2E_FULL_STACK, 'requires local docker-compose stack')

test('homepage loads', async ({ page }) => {
  await page.goto('/')
  const title = await page.title()
  expect(title).toBeTruthy()
})
