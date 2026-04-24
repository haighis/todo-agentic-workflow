import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import MessageRole from './MessageRole.vue'

describe('MessageRole.vue', () => {
  it('renders "You" for the user role', () => {
    const wrapper = mount(MessageRole, { props: { role: 'user' } })
    expect(wrapper.text()).toBe('You')
    expect(wrapper.classes()).toContain('bubble-agent-name')
  })

  it('renders "Violet" for the assistant role', () => {
    const wrapper = mount(MessageRole, { props: { role: 'assistant' } })
    expect(wrapper.text()).toBe('Violet')
  })
})
