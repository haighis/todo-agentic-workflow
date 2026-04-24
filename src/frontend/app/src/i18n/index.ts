// vue-i18n scaffold for Violet (plan-008 T18 / Sprint 4 Phase 1).
//
// Single English catalog for v1; the surrounding chrome ships in English while
// the agent itself is multi-language. Adding more locales later is mechanical
// (drop a JSON in ./locales and add it to `messages` + the loader).

import { createI18n } from 'vue-i18n'
import en from './locales/en.json'

export type MessageSchema = typeof en

// Composition-API mode (legacy: false) — required for <script setup>.
// Generic args are intentionally inferred; passing them explicitly tightens
// the `messages` map type in vue-i18n 9 in a way that doesn't accept the
// JSON catalog literal at the call site.
export const i18n = createI18n({
  legacy: false,
  locale: 'en',
  fallbackLocale: 'en',
  messages: {
    en,
  },
  // Keep missing-key warnings on in dev so untranslated strings surface fast.
  missingWarn: import.meta.env.DEV,
  fallbackWarn: import.meta.env.DEV,
})

export default i18n
