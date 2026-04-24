/**
 * Minimal oklch() -> sRGB converter used by the contrast smoke test.
 *
 * We ship this as a tiny helper rather than pulling in a full color library:
 * the tokens file is the only place colors are declared, so we only need a
 * converter for the oklch() form used there. The algorithm follows the
 * CSS Color Module Level 4 reference conversions (Oklab by Björn Ottosson).
 *
 * Inputs are parsed from the CSS grammar
 *     oklch(<L%> <C> <H> [/ <A>])
 * Lightness is a percentage, chroma is unitless, hue is in degrees (or
 * deg/rad/turn with the suffix explicit). Alpha is ignored — contrast
 * calculations always treat the color as fully opaque on the target
 * background, which matches what WCAG prescribes for AA body text.
 */

export interface Rgb {
  r: number
  g: number
  b: number
}

const OKLCH_RE =
  /oklch\(\s*([-\d.%]+)\s+([-\d.%]+)\s+([-\d.]+(?:deg|rad|turn)?)\s*(?:\/\s*[-\d.%]+\s*)?\)/i

function parseNumberOrPercent(token: string, scale: number): number {
  if (token.endsWith('%')) return (parseFloat(token.slice(0, -1)) / 100) * scale
  return parseFloat(token)
}

function parseHue(token: string): number {
  if (token.endsWith('rad')) return (parseFloat(token.slice(0, -3)) * 180) / Math.PI
  if (token.endsWith('turn')) return parseFloat(token.slice(0, -4)) * 360
  if (token.endsWith('deg')) return parseFloat(token.slice(0, -3))
  return parseFloat(token)
}

/**
 * Parse the first oklch(...) call in the provided string.
 * Returns { L, C, H } with L in [0, 1], C unitless, H in degrees.
 * Throws on an unparsable string — we want the test to fail loudly if a
 * future token file introduces a color form this helper doesn't handle.
 */
export function parseOklch(input: string): { L: number; C: number; H: number } {
  const match = OKLCH_RE.exec(input)
  if (!match) throw new Error(`parseOklch: could not parse "${input}"`)
  const [, lRaw, cRaw, hRaw] = match
  return {
    L: parseNumberOrPercent(lRaw, 1),
    C: parseNumberOrPercent(cRaw, 0.4), // percent chroma maxes at 0.4 per CSS Color 4
    H: parseHue(hRaw),
  }
}

/** Oklab -> linear sRGB (per CSS Color Module Level 4). */
function oklabToLinearSrgb(L: number, a: number, b: number): Rgb {
  const l_ = L + 0.3963377774 * a + 0.2158037573 * b
  const m_ = L - 0.1055613458 * a - 0.0638541728 * b
  const s_ = L - 0.0894841775 * a - 1.291485548 * b

  const l = l_ * l_ * l_
  const m = m_ * m_ * m_
  const s = s_ * s_ * s_

  return {
    r: +4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
    g: -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
    b: -0.0041960863 * l - 0.7034186147 * m + 1.707614701 * s,
  }
}

function linearToGamma(c: number): number {
  const abs = Math.abs(c)
  const sign = c < 0 ? -1 : 1
  return abs <= 0.0031308 ? 12.92 * c : sign * (1.055 * Math.pow(abs, 1 / 2.4) - 0.055)
}

/** oklch(L% C H) -> 8-bit sRGB [r, g, b] in [0, 255], clamped. */
export function oklchToSrgb(L: number, C: number, H: number): [number, number, number] {
  const hRad = (H * Math.PI) / 180
  const a = C * Math.cos(hRad)
  const b = C * Math.sin(hRad)
  const lin = oklabToLinearSrgb(L, a, b)
  const r = linearToGamma(lin.r)
  const g = linearToGamma(lin.g)
  const bl = linearToGamma(lin.b)
  const clamp = (v: number) => Math.max(0, Math.min(255, Math.round(v * 255)))
  return [clamp(r), clamp(g), clamp(bl)]
}

/** Convenience: parse an oklch() string and return sRGB [r, g, b] triplet. */
export function oklchStringToSrgb(input: string): [number, number, number] {
  const { L, C, H } = parseOklch(input)
  return oklchToSrgb(L, C, H)
}
