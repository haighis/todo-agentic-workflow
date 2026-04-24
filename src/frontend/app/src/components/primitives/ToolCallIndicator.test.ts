import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import ToolCallIndicator from './ToolCallIndicator.vue'

describe('ToolCallIndicator.vue', () => {
  it('renders an accent pill with spinner + running label by default', () => {
    const wrapper = mount(ToolCallIndicator, { props: { toolName: 'search_todos' } })
    expect(wrapper.classes()).toContain('pill')
    expect(wrapper.classes()).toContain('pill--accent')
    expect(wrapper.find('.tool-call-indicator-spinner').exists()).toBe(true)
    expect(wrapper.text()).toContain('Doing search_todos')
  })

  it('shows a check glyph on complete', () => {
    const wrapper = mount(ToolCallIndicator, {
      props: { toolName: 'plan_week', status: 'complete' },
    })
    expect(wrapper.find('.tool-call-indicator-check').exists()).toBe(true)
    expect(wrapper.find('.tool-call-indicator-spinner').exists()).toBe(false)
    expect(wrapper.text()).toContain('Did plan_week')
  })

  it('flips to the danger pill on error', () => {
    const wrapper = mount(ToolCallIndicator, {
      props: { toolName: 'flaky_tool', status: 'error' },
    })
    expect(wrapper.classes()).toContain('pill--danger')
    expect(wrapper.text()).toContain('Failed flaky_tool')
  })
})
