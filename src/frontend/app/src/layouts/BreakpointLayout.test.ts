import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'

// Stub out the two shells so the layout test only asserts selection
// logic, not the full shell trees (which transitively pull stores +
// vue-query + chat streaming).
vi.mock('../components/shells/MobileAppShell.vue', () => ({
  default: { template: '<div data-test="mobile-shell"/>' },
}))
vi.mock('../components/shells/DesktopAppShell.vue', () => ({
  default: { template: '<div data-test="desktop-shell"/>' },
}))

import BreakpointLayout from './BreakpointLayout.vue'

function stubMatchMedia(matches: boolean) {
  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    writable: true,
    value: (query: string) => ({
      matches,
      media: query,
      onchange: null,
      addEventListener: () => {},
      removeEventListener: () => {},
      addListener: () => {},
      removeListener: () => {},
      dispatchEvent: () => false,
    }),
  })
}

async function mountLayout() {
  setActivePinia(createPinia())
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/', name: 'home', component: { template: '<div/>' } }],
  })
  await router.push('/')
  await router.isReady()
  return mount(BreakpointLayout, { global: { plugins: [router] } })
}

describe('BreakpointLayout.vue', () => {
  const originalMatchMedia = window.matchMedia

  beforeEach(() => {
    // Default to mobile; individual tests override via stubMatchMedia.
    stubMatchMedia(false)
  })

  afterEach(() => {
    window.matchMedia = originalMatchMedia
  })

  it('mounts the mobile shell below the 900px breakpoint', async () => {
    stubMatchMedia(false)
    const wrapper = await mountLayout()
    expect(wrapper.find('[data-test="mobile-shell"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="desktop-shell"]').exists()).toBe(false)
  })

  it('mounts the desktop shell at or above the 900px breakpoint', async () => {
    stubMatchMedia(true)
    const wrapper = await mountLayout()
    expect(wrapper.find('[data-test="desktop-shell"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="mobile-shell"]').exists()).toBe(false)
  })
})
