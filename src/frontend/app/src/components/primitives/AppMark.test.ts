import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import AppMark from './AppMark.vue'

describe('AppMark.vue', () => {
  it('renders .app-mark with default glyph V', () => {
    const wrapper = mount(AppMark)
    expect(wrapper.classes()).toContain('app-mark')
    expect(wrapper.text()).toBe('V')
  })

  it('applies the md size modifier', () => {
    const wrapper = mount(AppMark, { props: { size: 'md' } })
    expect(wrapper.classes()).toContain('app-mark--md')
  })

  it('does not apply md modifier at size=sm', () => {
    const wrapper = mount(AppMark, { props: { size: 'sm' } })
    expect(wrapper.classes()).not.toContain('app-mark--md')
  })
})
