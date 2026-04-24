import { describe, expect, it, vi } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { ref } from 'vue'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'

import MobileAppShell from './MobileAppShell.vue'

vi.mock('@tanstack/vue-query', () => ({
  useQuery: () => ({ data: ref(null), isLoading: ref(false) }),
  useMutation: () => ({ mutate: vi.fn(), mutateAsync: vi.fn() }),
  useQueryClient: () => ({ invalidateQueries: vi.fn() }),
}))

async function mountShell(path: string) {
  setActivePinia(createPinia())
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      {
        path: '/today',
        name: 'today',
        component: { template: '<div data-test="today"/>' },
        meta: { title: 'Today' },
      },
      {
        path: '/chat',
        name: 'chat',
        component: { template: '<div data-test="chat"/>' },
        meta: { title: 'Chat' },
      },
      {
        path: '/review',
        name: 'review',
        component: { template: '<div data-test="review"/>' },
        meta: { title: 'Review' },
      },
      {
        path: '/reach',
        name: 'reach',
        component: { template: '<div data-test="reach"/>' },
        meta: { title: 'Reach' },
      },
    ],
  })
  await router.push(path)
  await router.isReady()
  const wrapper = mount(MobileAppShell, { global: { plugins: [router] } })
  return { wrapper, router }
}

describe('MobileAppShell.vue', () => {
  it('marks the tab matching the current route as active', async () => {
    const { wrapper } = await mountShell('/review')
    const activeTab = wrapper.find('.tabbar-item.active')
    expect(activeTab.exists()).toBe(true)
    expect(activeTab.text()).toContain('Review')
  })

  it('navigates to another tab on click', async () => {
    const { wrapper, router } = await mountShell('/today')
    const tabs = wrapper.findAll('button.tabbar-item')
    // find the "Chat" tab
    const chatTab = tabs.find((t) => t.text().includes('Chat'))
    expect(chatTab).toBeTruthy()
    await chatTab!.trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.name).toBe('chat')
  })

  it('binds the top-bar title from route meta', async () => {
    const { wrapper } = await mountShell('/reach')
    expect(wrapper.find('.app-top-bar-title').text()).toBe('Reach')
  })
})
