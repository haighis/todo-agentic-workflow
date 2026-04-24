import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { nextTick } from 'vue'
import { __resetPreferencesForTests, usePreferences } from './usePreferences'

describe('usePreferences', () => {
  beforeEach(() => {
    localStorage.clear()
    delete document.body.dataset.accent
    delete document.body.dataset.bubble
    __resetPreferencesForTests()
  })

  afterEach(() => {
    __resetPreferencesForTests()
  })

  it('defaults to violet + editorial when nothing is stored', () => {
    const { accent, bubble } = usePreferences()
    expect(accent.value).toBe('violet')
    expect(bubble.value).toBe('editorial')
    expect(document.body.dataset.accent).toBe('violet')
    expect(document.body.dataset.bubble).toBe('editorial')
  })

  it('reads persisted values on first call', () => {
    localStorage.setItem('violet_accent', 'moss')
    localStorage.setItem('violet_bubble', 'card')
    const { accent, bubble } = usePreferences()
    expect(accent.value).toBe('moss')
    expect(bubble.value).toBe('card')
    expect(document.body.dataset.accent).toBe('moss')
    expect(document.body.dataset.bubble).toBe('card')
  })

  it('ignores invalid persisted values', () => {
    localStorage.setItem('violet_accent', 'neon')
    localStorage.setItem('violet_bubble', 'holographic')
    const { accent, bubble } = usePreferences()
    expect(accent.value).toBe('violet')
    expect(bubble.value).toBe('editorial')
  })

  it('writes through to localStorage and document.body.dataset on change', async () => {
    const { accent, bubble } = usePreferences()
    accent.value = 'clay'
    bubble.value = 'minimal'
    await nextTick()
    expect(localStorage.getItem('violet_accent')).toBe('clay')
    expect(localStorage.getItem('violet_bubble')).toBe('minimal')
    expect(document.body.dataset.accent).toBe('clay')
    expect(document.body.dataset.bubble).toBe('minimal')
  })

  it('returns the same reactive singleton on repeat calls', () => {
    const a = usePreferences()
    const b = usePreferences()
    expect(a.accent).toBe(b.accent)
    expect(a.bubble).toBe(b.bubble)
  })
})
