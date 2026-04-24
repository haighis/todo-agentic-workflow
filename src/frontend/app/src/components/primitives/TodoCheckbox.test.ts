import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import TodoCheckbox from './TodoCheckbox.vue'

describe('TodoCheckbox.vue', () => {
  it('renders the .task-inline-check button with aria-pressed reflecting done', () => {
    const wrapper = mount(TodoCheckbox, { props: { done: false } })
    expect(wrapper.element.tagName).toBe('BUTTON')
    expect(wrapper.classes()).toContain('task-inline-check')
    expect(wrapper.classes()).not.toContain('done')
    expect(wrapper.attributes('aria-pressed')).toBe('false')
    expect(wrapper.find('svg').exists()).toBe(false)
  })

  it('shows the check glyph and .done class when done=true', () => {
    const wrapper = mount(TodoCheckbox, { props: { done: true } })
    expect(wrapper.classes()).toContain('done')
    expect(wrapper.attributes('aria-pressed')).toBe('true')
    expect(wrapper.find('svg').exists()).toBe(true)
  })

  it('emits toggle when clicked', async () => {
    const wrapper = mount(TodoCheckbox, { props: { done: false } })
    await wrapper.trigger('click')
    expect(wrapper.emitted('toggle')).toEqual([[]])
  })
})
