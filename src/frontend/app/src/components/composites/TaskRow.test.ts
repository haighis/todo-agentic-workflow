import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import TaskRow from './TaskRow.vue'

describe('TaskRow.vue', () => {
  it('renders the row shell + title from the title slot', () => {
    const wrapper = mount(TaskRow, { slots: { title: 'Pay rent' } })
    expect(wrapper.classes()).toContain('task-row')
    expect(wrapper.find('.task-row-title').text()).toBe('Pay rent')
  })

  it('adds .done on the title when done=true and shows check glyph', () => {
    const wrapper = mount(TaskRow, {
      props: { done: true },
      slots: { title: 'Paid' },
    })
    expect(wrapper.find('.task-row-title').classes()).toContain('done')
    expect(wrapper.find('.task-inline-check').classes()).toContain('done')
    expect(wrapper.find('svg').exists()).toBe(true)
  })

  it('renders meta slot only when provided', () => {
    const bare = mount(TaskRow, { slots: { title: 't' } })
    expect(bare.find('.task-row-meta').exists()).toBe(false)
    const withMeta = mount(TaskRow, {
      slots: { title: 't', meta: '<span class="pill">Today</span>' },
    })
    expect(withMeta.find('.task-row-meta').exists()).toBe(true)
  })
})
