import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import Button from './Button.vue'

describe('Button.vue', () => {
  it('renders with the .btn root class and default-slot content', () => {
    const wrapper = mount(Button, { slots: { default: 'Save' } })
    expect(wrapper.classes()).toContain('btn')
    expect(wrapper.text()).toBe('Save')
  })

  it('adds a variant modifier when variant prop is set', () => {
    const wrapper = mount(Button, { props: { variant: 'accent' } })
    expect(wrapper.classes()).toContain('btn--accent')
  })

  it('forwards the type attribute and defaults to button', () => {
    const a = mount(Button)
    expect(a.attributes('type')).toBe('button')
    const b = mount(Button, { props: { type: 'submit' } })
    expect(b.attributes('type')).toBe('submit')
  })
})
