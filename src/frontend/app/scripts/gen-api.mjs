#!/usr/bin/env node
/**
 * Regenerate the typed OpenAPI schema from the backend swagger artifact.
 *
 * Inputs:
 *   ../../backend/artifacts/swagger.json   (relative to this script)
 *
 * Outputs:
 *   src/api/generated/schema.ts
 *
 * Resilience: if the swagger.json is missing (common on a clean clone before
 * the .NET build runs), we print a warning and exit 0. CI that requires a
 * fresh schema can run the backend's gen-swagger script first; local dev
 * shouldn't be blocked by it.
 *
 * Per ADR-008 the generated file is never edited by hand. Sprint 4 ships
 * with hand-curated DTOs in src/api/types.ts; the generated schema slot
 * exists for plan-008 Phase 3+ to wire up.
 */
import { execSync } from 'node:child_process'
import { existsSync, mkdirSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const __dirname = dirname(fileURLToPath(import.meta.url))
const repoFrontendApp = resolve(__dirname, '..')
const swaggerPath = resolve(repoFrontendApp, '../../backend/artifacts/swagger.json')
const outPath = resolve(repoFrontendApp, 'src/api/generated/schema.ts')

if (!existsSync(swaggerPath)) {
  console.warn(`[gen-api] swagger.json not found at ${swaggerPath}.`)
  console.warn('[gen-api] Run scripts/gen-swagger.{ps1,sh} from the backend first if you need a fresh schema.')
  console.warn('[gen-api] Skipping generation (exit 0 so local dev / CI without the backend stays green).')
  process.exit(0)
}

mkdirSync(dirname(outPath), { recursive: true })

try {
  // openapi-typescript 7.x ships a CLI; invoke via npx so we don't need
  // a global install.
  execSync(`npx --no-install openapi-typescript "${swaggerPath}" -o "${outPath}"`, {
    stdio: 'inherit',
    cwd: repoFrontendApp,
  })
  console.log(`[gen-api] Wrote ${outPath}`)
  process.exit(0)
} catch (err) {
  console.error('[gen-api] Generation failed:', err?.message ?? err)
  process.exit(1)
}
