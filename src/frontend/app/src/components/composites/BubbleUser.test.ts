import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import BubbleUser from './BubbleUser.vue'

describe('BubbleUser.vue', () => {
  it('renders .bubble-user around the default slot', () => {
    const wrapper = mount(BubbleUser, { slots: { default: 'Remind me at 3' } })
    expect(wrapper.classes()).toContain('bubble-user')
    expect(wrapper.text()).toBe('Remind me at 3')
  })
})
