import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import Kbd from './Kbd.vue'

describe('Kbd.vue', () => {
  it('renders a <kbd> element with the .kbd class and slot content', () => {
    const wrapper = mount(Kbd, { slots: { default: 'Ctrl' } })
    expect(wrapper.element.tagName).toBe('KBD')
    expect(wrapper.classes()).toContain('kbd')
    expect(wrapper.text()).toBe('Ctrl')
  })
})
