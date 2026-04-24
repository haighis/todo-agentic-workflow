// Minimal toast system (plan-008 Phase 6 / T6).
//
// Exposes a shared reactive toast queue + a `show()` helper. Toasts auto-
// dismiss after 4 seconds, or can be dismissed manually by id. The
// `ToastHost` component at the app root reads the queue and renders via
// teleport. See `primitives/Toast.vue` for the visual port.
//
// Per ADR-009 this composable stays state-light: we keep a module-level
// reactive array so every call site observes the same queue. Tests reset
// it via the exported `clearToasts()`.

import { readonly, ref } from 'vue'

export type ToastVariant = 'info' | 'danger' | 'success'

export interface ToastInput {
  message: string
  variant?: ToastVariant
  /** Override the default 4s duration. Pass 0 to disable auto-dismiss. */
  timeoutMs?: number
}

export interface ToastEntry {
  id: number
  message: string
  variant: ToastVariant
  timeoutMs: number
}

const DEFAULT_TIMEOUT_MS = 4_000

// Module-level shared state — all `useToast()` calls observe the same queue.
const toasts = ref<ToastEntry[]>([])
let nextId = 1
const timers = new Map<number, ReturnType<typeof setTimeout>>()

function scheduleDismiss(id: number, timeoutMs: number): void {
  if (timeoutMs <= 0) return
  if (typeof window === 'undefined' && typeof globalThis.setTimeout !== 'function') return
  const handle = setTimeout(() => {
    dismiss(id)
  }, timeoutMs)
  timers.set(id, handle)
}

function dismiss(id: number): void {
  const handle = timers.get(id)
  if (handle) {
    clearTimeout(handle)
    timers.delete(id)
  }
  toasts.value = toasts.value.filter((t) => t.id !== id)
}

function show(input: ToastInput): number {
  const id = nextId++
  const entry: ToastEntry = {
    id,
    message: input.message,
    variant: input.variant ?? 'info',
    timeoutMs: input.timeoutMs ?? DEFAULT_TIMEOUT_MS,
  }
  toasts.value = [...toasts.value, entry]
  scheduleDismiss(id, entry.timeoutMs)
  return id
}

function clearToasts(): void {
  for (const handle of timers.values()) clearTimeout(handle)
  timers.clear()
  toasts.value = []
}

export function useToast() {
  return {
    /** Readonly view of the current toast queue. */
    toasts: readonly(toasts),
    show,
    dismiss,
    clearToasts,
  }
}

// Re-export the module-level queue for the ToastHost component. The
// component reads this directly so the queue survives unmount/remount.
export const toastQueue = toasts
