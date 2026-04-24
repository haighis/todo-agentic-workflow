import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import SidebarListItem from './SidebarListItem.vue'

describe('SidebarListItem.vue', () => {
  it('renders as a button with label + count', () => {
    const wrapper = mount(SidebarListItem, {
      props: { label: 'Inbox', active: false, count: 4 },
    })
    expect(wrapper.element.tagName).toBe('BUTTON')
    expect(wrapper.text()).toContain('Inbox')
    expect(wrapper.find('.sidebar-item-count').text()).toBe('4')
    expect(wrapper.attributes('aria-current')).toBeUndefined()
  })

  it('applies active modifier + aria-current="page" when active', () => {
    const wrapper = mount(SidebarListItem, {
      props: { label: 'Today', active: true },
    })
    expect(wrapper.classes()).toContain('sidebar-item--active')
    expect(wrapper.attributes('aria-current')).toBe('page')
  })

  it('emits click when pressed', async () => {
    const wrapper = mount(SidebarListItem, {
      props: { label: 'Tasks', active: false },
    })
    await wrapper.trigger('click')
    expect(wrapper.emitted('click')).toBeTruthy()
  })
})
