import { describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { ref } from 'vue'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'

import AppSidebar from './AppSidebar.vue'

// Mock vue-query with a minimal stub so AppSidebar can render in isolation.
vi.mock('@tanstack/vue-query', () => ({
  useQuery: () => ({ data: ref([]), isLoading: ref(false) }),
  useMutation: () => ({ mutate: vi.fn(), mutateAsync: vi.fn() }),
  useQueryClient: () => ({ invalidateQueries: vi.fn() }),
}))

// Mock the lists store so we can inject fixture data per test.
const listsData = ref<Array<{ id: string; name: string }>>([
  { id: 'list-1', name: 'Groceries' },
  { id: 'list-2', name: 'Work' },
])
const goalsData = ref<Array<{ id: string; title: string }>>([])
const createMock = vi.fn()
vi.mock('../../stores/lists', () => ({
  useListsStore: () => ({
    useListsQuery: () => ({ data: listsData, isLoading: ref(false) }),
    create: { mutate: createMock },
  }),
}))

vi.mock('../../stores/goals', () => ({
  useGoalsStore: () => ({
    useGoalsQuery: () => ({ data: goalsData, isLoading: ref(false) }),
    create: { mutate: vi.fn() },
  }),
}))

async function mountSidebar(currentPath = '/today') {
  setActivePinia(createPinia())
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/today', name: 'today', component: { template: '<div/>' } },
      { path: '/review', name: 'review', component: { template: '<div/>' } },
      { path: '/reach', name: 'reach', component: { template: '<div/>' } },
      {
        path: '/lists/:listId/todos/:todoId',
        name: 'list-todo',
        component: { template: '<div/>' },
      },
      { path: '/lists/:listId', name: 'list', component: { template: '<div/>' } },
      { path: '/goals/:goalId', name: 'goal', component: { template: '<div/>' } },
    ],
  })
  await router.push(currentPath)
  await router.isReady()
  return mount(AppSidebar, { global: { plugins: [router] } })
}

describe('AppSidebar.vue', () => {
  it('renders lists as router-linked sidebar items', async () => {
    const wrapper = await mountSidebar('/today')
    const html = wrapper.html()
    expect(html).toContain('Inbox')
    expect(html).toContain('Groceries')
    expect(html).toContain('Work')
    expect(html).toContain('Today')
    expect(html).toContain('Review')
  })

  it('marks the primary nav item active via aria-current', async () => {
    const wrapper = await mountSidebar('/review')
    const active = wrapper.findAll('[aria-current="page"]')
    expect(active.length).toBeGreaterThan(0)
    expect(active.some((el) => el.text().includes('Review'))).toBe(true)
  })

  it('forwards AddListInline create events to the lists store mutation', async () => {
    createMock.mockClear()
    const wrapper = await mountSidebar('/today')
    // The first AddListInline in the tree is for lists. Type into its input
    // and press Enter so the @create bubbles up.
    const addInputs = wrapper.findAll('.add-list-inline input')
    expect(addInputs.length).toBeGreaterThan(0)
    await addInputs[0]!.setValue('Reading list')
    await addInputs[0]!.trigger('keydown', { key: 'Enter' })
    expect(createMock).toHaveBeenCalledWith({ name: 'Reading list' })
  })
})
