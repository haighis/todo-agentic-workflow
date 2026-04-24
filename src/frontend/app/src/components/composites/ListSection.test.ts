import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import ListSection from './ListSection.vue'

describe('ListSection.vue', () => {
  it('renders an <h2> title and the count label', () => {
    const wrapper = mount(ListSection, {
      props: { title: 'Today', count: 5 },
      slots: { default: '<div data-test="row"/>' },
    })
    expect(wrapper.find('h2').text()).toBe('Today')
    expect(wrapper.find('.count').text()).toBe('5 things')
    expect(wrapper.find('[data-test="row"]').exists()).toBe(true)
  })

  it('uses the singular "thing" label when count is 1', () => {
    const wrapper = mount(ListSection, {
      props: { title: 'Done', count: 1 },
    })
    expect(wrapper.find('.count').text()).toBe('1 thing')
  })
})
