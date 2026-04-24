import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import MobileShell from './MobileShell.vue'

describe('MobileShell.vue', () => {
  it('renders the .app shell with header + scroll body + tab-bar slot', () => {
    const wrapper = mount(MobileShell, {
      slots: {
        'header-leading': '<div data-test="lead"/>',
        'header-title': 'Morning',
        'header-sub': 'Tuesday',
        'header-actions': '<button data-test="act"/>',
        default: '<div data-test="body"/>',
        'tab-bar': '<nav data-test="tb"/>',
      },
    })

    expect(wrapper.classes()).toContain('app')
    expect(wrapper.find('.app-top').exists()).toBe(true)
    expect(wrapper.find('.app-top-title').text()).toBe('Morning')
    expect(wrapper.find('.app-top-sub').text()).toBe('Tuesday')
    expect(wrapper.find('[data-test="lead"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="act"]').exists()).toBe(true)
    expect(wrapper.find('.chat-scroll [data-test="body"]').exists()).toBe(true)
    expect(wrapper.find('.app-tab-slot [data-test="tb"]').exists()).toBe(true)
  })

  it('omits tab-bar wrapper when slot is not provided', () => {
    const wrapper = mount(MobileShell, { slots: { default: 'body' } })
    expect(wrapper.find('.app-tab-slot').exists()).toBe(false)
  })
})
