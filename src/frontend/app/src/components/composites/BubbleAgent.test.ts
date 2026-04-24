import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import BubbleAgent from './BubbleAgent.vue'

describe('BubbleAgent.vue', () => {
  it('renders the .bubble-agent shape with mark / name / body', () => {
    const wrapper = mount(BubbleAgent, {
      slots: {
        mark: 'V',
        name: 'Violet',
        default: 'Good morning, Noor.',
      },
    })
    expect(wrapper.classes()).toContain('bubble-agent')
    expect(wrapper.find('.bubble-agent-mark').text()).toBe('V')
    expect(wrapper.find('.bubble-agent-name').text()).toBe('Violet')
    expect(wrapper.find('.bubble-agent-text').text()).toBe('Good morning, Noor.')
  })

  it('provides default mark + name when not slotted', () => {
    const wrapper = mount(BubbleAgent, { slots: { default: 'hi' } })
    expect(wrapper.find('.bubble-agent-mark').text()).toBe('V')
    expect(wrapper.find('.bubble-agent-name').text()).toBe('Violet')
  })
})
