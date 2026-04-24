import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import TaskInline from './TaskInline.vue'

describe('TaskInline.vue', () => {
  it('renders title + default (not-done) state', () => {
    const wrapper = mount(TaskInline, {
      slots: { title: 'Call Sam' },
    })
    expect(wrapper.classes()).toContain('task-inline')
    expect(wrapper.find('.task-inline-title').text()).toBe('Call Sam')
    const check = wrapper.find('.task-inline-check')
    expect(check.classes()).not.toContain('done')
    expect(check.find('svg').exists()).toBe(false)
  })

  it('adds .done class + renders check glyph when done', () => {
    const wrapper = mount(TaskInline, {
      props: { done: true },
      slots: { title: 'Done thing' },
    })
    const check = wrapper.find('.task-inline-check')
    expect(check.classes()).toContain('done')
    expect(check.find('svg').exists()).toBe(true)
  })

  it('emits toggle when the check is clicked', async () => {
    const wrapper = mount(TaskInline, { slots: { title: 't' } })
    await wrapper.find('.task-inline-check').trigger('click')
    expect(wrapper.emitted('toggle')).toHaveLength(1)
  })

  it('renders meta slot inside .task-inline-meta when provided', () => {
    const wrapper = mount(TaskInline, {
      slots: { title: 't', meta: '<span data-test="pill"/>' },
    })
    const meta = wrapper.find('.task-inline-meta')
    expect(meta.exists()).toBe(true)
    expect(meta.find('[data-test="pill"]').exists()).toBe(true)
  })
})
