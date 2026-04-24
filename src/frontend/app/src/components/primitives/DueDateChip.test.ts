import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import DueDateChip from './DueDateChip.vue'

describe('DueDateChip.vue', () => {
  it('uses the danger variant when explicitly overdue', () => {
    const wrapper = mount(DueDateChip, { props: { overdue: true } })
    expect(wrapper.classes()).toContain('pill--danger')
    expect(wrapper.text()).toBe('Overdue')
  })

  it('uses the neutral variant for a future due date label', () => {
    const wrapper = mount(DueDateChip, { props: { label: 'Tomorrow' } })
    expect(wrapper.classes()).not.toContain('pill--danger')
    expect(wrapper.text()).toBe('Tomorrow')
  })

  it('flips to danger when the parsed dueDate is in the past', () => {
    const past = new Date(Date.now() - 24 * 60 * 60 * 1000).toISOString()
    const wrapper = mount(DueDateChip, { props: { dueDate: past } })
    expect(wrapper.classes()).toContain('pill--danger')
  })
})
