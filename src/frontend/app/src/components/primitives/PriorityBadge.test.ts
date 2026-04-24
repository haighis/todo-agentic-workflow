import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import PriorityBadge from './PriorityBadge.vue'

describe('PriorityBadge.vue', () => {
  it('renders an accent pill for high priority', () => {
    const wrapper = mount(PriorityBadge, { props: { priority: 'high' } })
    expect(wrapper.classes()).toContain('pill')
    expect(wrapper.classes()).toContain('pill--accent')
    expect(wrapper.text()).toBe('High')
  })

  it('renders a neutral pill for med + low', () => {
    const med = mount(PriorityBadge, { props: { priority: 'med' } })
    expect(med.classes()).toContain('pill')
    expect(med.classes()).not.toContain('pill--accent')
    expect(med.text()).toBe('Medium')

    const low = mount(PriorityBadge, { props: { priority: 'low' } })
    expect(low.text()).toBe('Low')
  })

  it('embeds the flag glyph for the visual cue', () => {
    const wrapper = mount(PriorityBadge, { props: { priority: 'high' } })
    expect(wrapper.find('svg').exists()).toBe(true)
  })
})
