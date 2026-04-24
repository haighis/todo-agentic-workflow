import { beforeEach, describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import TweaksPanel, { shouldShow, accentSwatch } from './TweaksPanel.vue'
import { __resetPreferencesForTests } from '../../composables/usePreferences'

describe('TweaksPanel.vue', () => {
  beforeEach(() => {
    try {
      localStorage.clear()
    } catch {
      /* jsdom may throw in edge cases; ignore */
    }
    delete document.body.dataset.accent
    delete document.body.dataset.bubble
    __resetPreferencesForTests()
  })

  it('exports a dev-gated shouldShow boolean', () => {
    expect(typeof shouldShow).toBe('boolean')
    // Vitest runs with import.meta.env.DEV === true by default, so the
    // panel should be visible in the test environment.
    expect(shouldShow).toBe(true)
  })

  it('returns an oklch swatch per accent id', () => {
    expect(accentSwatch('violet')).toMatch(/^oklch/)
    expect(accentSwatch('moss')).toMatch(/^oklch/)
    // Unknown id falls back to the violet swatch so the UI never breaks.
    expect(accentSwatch('??')).toBe(accentSwatch('violet'))
  })

  it('renders accent + bubble rows and reflects the current prefs', () => {
    const wrapper = mount(TweaksPanel)
    expect(wrapper.classes()).toContain('tweaks')
    expect(wrapper.classes()).toContain('open')
    expect(wrapper.findAll('.tweaks-sw')).toHaveLength(4)
    expect(wrapper.findAll('.tweaks-opt')).toHaveLength(3)
    // Default violet accent is marked active.
    const activeSwatches = wrapper.findAll('.tweaks-sw.active')
    expect(activeSwatches).toHaveLength(1)
  })

  it('updates preferences + body dataset when a swatch is clicked', async () => {
    const wrapper = mount(TweaksPanel)
    const swatches = wrapper.findAll('.tweaks-sw')
    // Index 2 is moss (after violet, clay, moss, wheat).
    await swatches[2].trigger('click')
    expect(document.body.dataset.accent).toBe('moss')
  })

  it('updates bubble when a bubble option is clicked', async () => {
    const wrapper = mount(TweaksPanel)
    const opts = wrapper.findAll('.tweaks-opt')
    await opts[2].trigger('click')
    expect(document.body.dataset.bubble).toBe('minimal')
  })
})
