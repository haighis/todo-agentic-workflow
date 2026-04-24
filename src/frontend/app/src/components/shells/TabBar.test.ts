import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import TabBar from './TabBar.vue'

describe('TabBar.vue', () => {
  const items = [
    { id: 'chat', label: 'Chat' },
    { id: 'tasks', label: 'Tasks' },
    { id: 'review', label: 'Review' },
  ]

  it('renders a button per item with active + aria-current on the selected one', () => {
    const wrapper = mount(TabBar, {
      props: { items, active: 'tasks' },
    })

    const buttons = wrapper.findAll('button.tabbar-item')
    expect(buttons).toHaveLength(3)
    expect(buttons[0].classes()).not.toContain('active')
    expect(buttons[1].classes()).toContain('active')
    expect(buttons[1].attributes('aria-current')).toBe('page')
    expect(buttons[0].attributes('aria-current')).toBeUndefined()
  })

  it('emits update:active when a different tab is clicked', async () => {
    const wrapper = mount(TabBar, {
      props: { items, active: 'chat' },
    })
    await wrapper.findAll('button.tabbar-item')[2].trigger('click')
    expect(wrapper.emitted('update:active')).toEqual([['review']])
  })

  it('does not re-emit when the active tab is clicked', async () => {
    const wrapper = mount(TabBar, {
      props: { items, active: 'chat' },
    })
    await wrapper.findAll('button.tabbar-item')[0].trigger('click')
    expect(wrapper.emitted('update:active')).toBeUndefined()
  })
})
