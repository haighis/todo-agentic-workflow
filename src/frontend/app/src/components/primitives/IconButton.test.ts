import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import IconButton from './IconButton.vue'

describe('IconButton.vue', () => {
  it('renders a button with .icon-btn class and default slot content', () => {
    const wrapper = mount(IconButton, {
      props: { ariaLabel: 'Search' },
      slots: { default: '<svg data-test="icon"/>' },
    })
    expect(wrapper.element.tagName).toBe('BUTTON')
    expect(wrapper.classes()).toContain('icon-btn')
    expect(wrapper.find('[data-test="icon"]').exists()).toBe(true)
  })

  it('respects the disabled prop', () => {
    const wrapper = mount(IconButton, {
      props: { ariaLabel: 'Close', disabled: true },
    })
    expect(wrapper.attributes('disabled')).toBeDefined()
  })
})
