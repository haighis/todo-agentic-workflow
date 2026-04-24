import { ref, watch, type Ref } from 'vue'

/**
 * Violet design preferences (ADR-004).
 *
 * `accent` picks one of the four accent themes; `bubble` picks one of the
 * three chat-bubble treatments. Both are reactive refs that write through
 * to `localStorage` and set `document.body.dataset.{accent|bubble}` so the
 * CSS `body[data-accent="..."]` / `body[data-bubble="..."]` rules swap
 * without any component knowing about them.
 *
 * Keys are namespaced with `violet_` per ADR-004 §2.
 */

export type Accent = 'violet' | 'clay' | 'moss' | 'wheat'
export type Bubble = 'editorial' | 'card' | 'minimal'

export const ACCENTS: readonly Accent[] = ['violet', 'clay', 'moss', 'wheat'] as const
export const BUBBLES: readonly Bubble[] = ['editorial', 'card', 'minimal'] as const

const ACCENT_KEY = 'violet_accent'
const BUBBLE_KEY = 'violet_bubble'

const DEFAULT_ACCENT: Accent = 'violet'
const DEFAULT_BUBBLE: Bubble = 'editorial'

function isAccent(value: unknown): value is Accent {
  return typeof value === 'string' && (ACCENTS as readonly string[]).includes(value)
}

function isBubble(value: unknown): value is Bubble {
  return typeof value === 'string' && (BUBBLES as readonly string[]).includes(value)
}

function readStored<T>(key: string, guard: (value: unknown) => value is T, fallback: T): T {
  if (typeof localStorage === 'undefined') return fallback
  try {
    const raw = localStorage.getItem(key)
    return guard(raw) ? raw : fallback
  } catch {
    return fallback
  }
}

function writeStored(key: string, value: string): void {
  if (typeof localStorage === 'undefined') return
  try {
    localStorage.setItem(key, value)
  } catch {
    /* quota / private-mode: swallow — DOM state is still applied */
  }
}

function applyBodyAttribute(attr: 'accent' | 'bubble', value: string): void {
  if (typeof document === 'undefined' || !document.body) return
  document.body.dataset[attr] = value
}

interface UsePreferences {
  accent: Ref<Accent>
  bubble: Ref<Bubble>
}

let singleton: UsePreferences | null = null

/**
 * Returns a reactive preferences handle. Idempotent: multiple callers
 * share the same refs so updating one place updates everywhere.
 */
export function usePreferences(): UsePreferences {
  if (singleton) return singleton

  const accent = ref<Accent>(readStored(ACCENT_KEY, isAccent, DEFAULT_ACCENT))
  const bubble = ref<Bubble>(readStored(BUBBLE_KEY, isBubble, DEFAULT_BUBBLE))

  // Apply once on creation so SSR/static boots pick up the attribute.
  applyBodyAttribute('accent', accent.value)
  applyBodyAttribute('bubble', bubble.value)

  watch(accent, (next) => {
    writeStored(ACCENT_KEY, next)
    applyBodyAttribute('accent', next)
  })

  watch(bubble, (next) => {
    writeStored(BUBBLE_KEY, next)
    applyBodyAttribute('bubble', next)
  })

  singleton = { accent, bubble }
  return singleton
}

/**
 * Test-only reset. Clears the module-level cache so the next
 * `usePreferences()` call re-reads localStorage. Callers are responsible
 * for clearing localStorage / document.body.dataset themselves.
 */
export function __resetPreferencesForTests(): void {
  singleton = null
}
