import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import SuggestChip from './SuggestChip.vue'

describe('SuggestChip.vue', () => {
  it('renders as a button with the .suggest-chip class and slot content', () => {
    const wrapper = mount(SuggestChip, { slots: { default: 'Plan my week' } })
    expect(wrapper.element.tagName).toBe('BUTTON')
    expect(wrapper.classes()).toContain('suggest-chip')
    expect(wrapper.text()).toContain('Plan my week')
  })

  it('emits click when activated', async () => {
    const wrapper = mount(SuggestChip)
    await wrapper.trigger('click')
    expect(wrapper.emitted('click')).toHaveLength(1)
  })

  it('renders icon slot before default slot', () => {
    const wrapper = mount(SuggestChip, {
      slots: { icon: '<i class="icon-spark"/>', default: 'Sparks' },
    })
    expect(wrapper.html()).toContain('icon-spark')
    expect(wrapper.text()).toContain('Sparks')
  })
})
