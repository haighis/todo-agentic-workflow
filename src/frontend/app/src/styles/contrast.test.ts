/**
 * WCAG 2.1 AA contrast floor — ADR-004 §5.
 *
 * Every --fg-N foreground on --bg, and every accent-themed
 * (--accent-deep on --accent-soft) pair, must clear:
 *   - 4.5 : 1 for body text
 *   - 3 : 1 for large text (>= 18pt or >= 14pt bold)
 *
 * If a future token change drops below the floor, this test fails
 * the build. The values below mirror src/styles/tokens.css — keep
 * them in sync if that file is amended.
 */

import { describe, expect, it } from 'vitest'
import { rgb as rgbContrast } from 'wcag-contrast'
import { oklchStringToSrgb } from './oklch'

const AA_BODY = 4.5
const AA_LARGE = 3

// ---- Token values mirrored from tokens.css ---------------------------------
// (only the ones the contrast floor cares about)
const bg = 'oklch(97.5% 0.010 80)' // --bone / --bg

// Body-tier foregrounds must clear AA body (4.5:1). Per ADR-004 §5 the
// --fg-4 caption tier is the floor: it is only used for large-text /
// non-meaning-bearing captions, so it is validated against AA large (3:1).
const fgBody = {
  'fg-1 (ink-deep)': 'oklch(16% 0.020 40)',
  'fg-2 (ink)': 'oklch(24% 0.025 45)',
  'fg-3 (clay-500)': 'oklch(48% 0.040 50)',
} as const

const fgLarge = {
  'fg-4 (clay-300, captions)': 'oklch(65% 0.040 55)',
} as const

// Accent theme pairs: --accent-deep on --accent-soft
const accentPairs = {
  violet: { deep: 'oklch(28% 0.055 310)', soft: 'oklch(93% 0.025 310)' },
  clay: { deep: 'oklch(35% 0.075 35)', soft: 'oklch(94% 0.025 55)' },
  moss: { deep: 'oklch(30% 0.045 140)', soft: 'oklch(93% 0.025 135)' },
  wheat: { deep: 'oklch(38% 0.065 75)', soft: 'oklch(94% 0.035 85)' },
} as const

function contrast(fgOklch: string, bgOklch: string): number {
  const fgRgb = oklchStringToSrgb(fgOklch)
  const bgRgb = oklchStringToSrgb(bgOklch)
  return rgbContrast(fgRgb, bgRgb)
}

describe('WCAG AA contrast floor', () => {
  describe('body-tier foregrounds on --bg', () => {
    it.each(Object.entries(fgBody))('%s clears AA body (4.5:1)', (_name, fgOklch) => {
      const ratio = contrast(fgOklch, bg)
      expect(ratio, `expected >= ${AA_BODY}, got ${ratio.toFixed(2)}`).toBeGreaterThanOrEqual(
        AA_BODY,
      )
    })
  })

  describe('caption-tier foregrounds on --bg', () => {
    it.each(Object.entries(fgLarge))('%s clears AA large (3:1)', (_name, fgOklch) => {
      const ratio = contrast(fgOklch, bg)
      expect(ratio, `expected >= ${AA_LARGE}, got ${ratio.toFixed(2)}`).toBeGreaterThanOrEqual(
        AA_LARGE,
      )
    })
  })

  describe('accent-deep on accent-soft', () => {
    it.each(Object.entries(accentPairs))(
      '%s theme clears AA large (3:1)',
      (_name, { deep, soft }) => {
        const ratio = contrast(deep, soft)
        expect(ratio, `expected ≥ ${AA_LARGE}, got ${ratio.toFixed(2)}`).toBeGreaterThanOrEqual(
          AA_LARGE,
        )
      },
    )
  })

  it('oklch sanity: black on white is ~21:1', () => {
    const ratio = contrast('oklch(0% 0 0)', 'oklch(100% 0 0)')
    expect(ratio).toBeGreaterThan(20)
  })
})
