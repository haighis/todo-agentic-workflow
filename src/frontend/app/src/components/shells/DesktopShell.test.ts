import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import DesktopShell from './DesktopShell.vue'

describe('DesktopShell.vue', () => {
  it('renders three regions with sidebar / main / rail slots', () => {
    const wrapper = mount(DesktopShell, {
      slots: {
        sidebar: '<div data-test="side"/>',
        main: '<div data-test="main"/>',
        rail: '<div data-test="rail"/>',
      },
    })
    expect(wrapper.classes()).toContain('desk')
    expect(wrapper.find('aside.desk-side [data-test="side"]').exists()).toBe(true)
    expect(wrapper.find('div.desk-main [data-test="main"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="rail"]').exists()).toBe(true)
  })
})
