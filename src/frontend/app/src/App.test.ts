import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createRouter, createMemoryHistory } from 'vue-router'
import { QueryClient, VueQueryPlugin } from '@tanstack/vue-query'
import App from './App.vue'
import HomeView from './views/HomeView.vue'

describe('App.vue', () => {
  it('mounts and renders the Sprint 0 scaffold heading', async () => {
    const router = createRouter({
      history: createMemoryHistory(),
      routes: [{ path: '/', name: 'home', component: HomeView }],
    })

    router.push('/')
    await router.isReady()

    const queryClient = new QueryClient()
    const wrapper = mount(App, {
      global: {
        plugins: [createPinia(), router, [VueQueryPlugin, { queryClient }]],
      },
    })

    expect(wrapper.text()).toContain('Violet')
    expect(wrapper.text()).toContain('Sprint 0 scaffold')
  })
})
