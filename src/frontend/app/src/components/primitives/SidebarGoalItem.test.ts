import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import SidebarGoalItem from './SidebarGoalItem.vue'

describe('SidebarGoalItem.vue', () => {
  it('renders with the goal modifier + default Target glyph', () => {
    const wrapper = mount(SidebarGoalItem, {
      props: { label: 'Ship Sprint 5', active: false },
    })
    expect(wrapper.classes()).toContain('sidebar-item--goal')
    expect(wrapper.find('svg').exists()).toBe(true)
    expect(wrapper.text()).toContain('Ship Sprint 5')
  })

  it('marks active goals with aria-current="page"', () => {
    const wrapper = mount(SidebarGoalItem, {
      props: { label: 'Launch v1', active: true },
    })
    expect(wrapper.classes()).toContain('sidebar-item--active')
    expect(wrapper.attributes('aria-current')).toBe('page')
  })
})
