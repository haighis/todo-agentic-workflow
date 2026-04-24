/**
 * Focus-ring invariant — ADR-004 §5.
 *
 * The universal :focus-visible rule lives in src/styles/focus.css and
 * MUST NOT be overridden anywhere under src/components/. A "suppression"
 * is any CSS declaration that targets :focus-visible directly. Components
 * that need a different shape use the .focus-ring-inset helper instead.
 *
 * This test is a simple grep-based guard. It walks src/components/ (if
 * present) and fails if any .css / .vue / .scss file contains a
 * `:focus-visible` selector. It passes trivially when the directory
 * does not yet exist, so it is safe to land before ADR-008 populates
 * components.
 */

import { describe, expect, it } from 'vitest'
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs'
import { join, resolve } from 'node:path'

const COMPONENTS_DIR = resolve(__dirname, '..', 'components')
const OFFENDING_PATTERN = /:focus-visible/

function walk(dir: string, acc: string[] = []): string[] {
  if (!existsSync(dir)) return acc
  for (const entry of readdirSync(dir)) {
    const full = join(dir, entry)
    const s = statSync(full)
    if (s.isDirectory()) walk(full, acc)
    else if (/\.(vue|css|scss|sass|less)$/i.test(entry)) acc.push(full)
  }
  return acc
}

describe('focus-ring invariant', () => {
  it('no file under src/components/ overrides :focus-visible', () => {
    const files = walk(COMPONENTS_DIR)
    const offenders: Array<{ file: string; line: number; text: string }> = []
    for (const file of files) {
      const text = readFileSync(file, 'utf8')
      text.split(/\r?\n/).forEach((line, i) => {
        if (OFFENDING_PATTERN.test(line)) {
          offenders.push({ file, line: i + 1, text: line.trim() })
        }
      })
    }
    expect(
      offenders,
      `components must not override :focus-visible; use .focus-ring-inset instead. Offenders:\n${offenders
        .map((o) => `  ${o.file}:${o.line}  ${o.text}`)
        .join('\n')}`,
    ).toEqual([])
  })

  it('the universal rule is declared in src/styles/focus.css', () => {
    const focusCss = readFileSync(resolve(__dirname, 'focus.css'), 'utf8')
    expect(focusCss).toMatch(/:focus-visible\s*\{[^}]*box-shadow:\s*var\(--shadow-violet\)/s)
  })
})
