// Barrel for Violet's frontend test-support helpers.
//
// Import as `import { factories, setupTestServer } from '@/test-support'`
// (path alias permitting — otherwise use the relative path).

export * as factories from './factories'
export { defaultHandlers, setupTestServer } from './msw-handlers'
