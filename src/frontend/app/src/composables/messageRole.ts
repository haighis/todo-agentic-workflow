import type { Message } from '../api/types'

/**
 * The API can emit `MessageRole` as integers (0=user, 1=assistant) or
 * strings (camelCase, PascalCase, or strict enum name). Bubbles use this to
 * split user vs model content.
 */
/** API may serialize role as enum integers — tolerate `number` at runtime. */
export function isUserMessageRole(
  role: Message['role'] | number | string | undefined | null,
): boolean {
  if (role === 0 || role === '0') return true
  const s = String(role).trim().toLowerCase()
  return s === 'user'
}

