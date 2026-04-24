/**
 * Plan-008 T48 — automated slice of the “final sweep” checklist.
 *
 * Manual / periodic: grep `outline: none` outside `focus.css` helpers,
 * verify each pair restores a visible focus ring; review `src/api/generated`
 * via `npm run gen-api` + CI checksum when that pipeline exists.
 */
import { existsSync, readFileSync, readdirSync, statSync } from 'node:fs'
import { join, resolve } from 'node:path'

import { describe, expect, it } from 'vitest'

const APP_SRC = resolve(__dirname, '../../src')

function walk(dir: string, match: RegExp, acc: string[] = []): string[] {
  if (!existsSync(dir)) return acc
  for (const entry of readdirSync(dir)) {
    const full = join(dir, entry)
    const s = statSync(full)
    if (s.isDirectory()) walk(full, match, acc)
    else if (match.test(entry)) acc.push(full)
  }
  return acc
}

describe('plan-008 T48 compliance checks', () => {
  it('presentational primitives do not import Pinia stores', () => {
    const primitives = walk(join(APP_SRC, 'components/primitives'), /\.vue$/i)
    const offenders: string[] = []
    const storePattern = /from\s+['"][^'"]*stores\//
    for (const file of primitives) {
      if (storePattern.test(readFileSync(file, 'utf8'))) offenders.push(file)
    }
    expect(offenders, `no store imports under primitives: ${offenders.join(', ')}`).toEqual([])
  })

  it('leaf UI folder (if present) does not import Pinia stores', () => {
    const ui = join(APP_SRC, 'components/ui')
    if (!existsSync(ui)) return
    const files = walk(ui, /\.vue$/i)
    const offenders: string[] = []
    const storePattern = /from\s+['"][^'"]*stores\//
    for (const file of files) {
      if (storePattern.test(readFileSync(file, 'utf8'))) offenders.push(file)
    }
    expect(offenders).toEqual([])
  })
})
