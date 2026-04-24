import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import Pill from './Pill.vue'

describe('Pill.vue', () => {
  it('renders as a <span> with the .pill root class and slot content', () => {
    const wrapper = mount(Pill, { slots: { default: 'Today' } })
    expect(wrapper.element.tagName).toBe('SPAN')
    expect(wrapper.classes()).toContain('pill')
    expect(wrapper.text()).toBe('Today')
  })

  it('adds a variant modifier when variant prop is set', () => {
    const wrapper = mount(Pill, { props: { variant: 'danger' } })
    expect(wrapper.classes()).toContain('pill--danger')
  })
})
