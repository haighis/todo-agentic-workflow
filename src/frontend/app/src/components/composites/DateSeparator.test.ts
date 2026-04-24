import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import DateSeparator from './DateSeparator.vue'

describe('DateSeparator.vue', () => {
  it('renders the label wrapped in em-dashes with the .date-sep class', () => {
    const wrapper = mount(DateSeparator, { props: { label: 'today' } })
    expect(wrapper.classes()).toContain('date-sep')
    expect(wrapper.text()).toBe('— today —')
  })
})
