import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import TodoItemMenu from './TodoItemMenu.vue'

describe('TodoItemMenu.vue', () => {
  it('starts closed and toggles open on trigger click', async () => {
    const wrapper = mount(TodoItemMenu)
    expect(wrapper.find('.todo-item-menu-pop').exists()).toBe(false)
    expect(wrapper.find('.todo-item-menu-trigger').attributes('aria-expanded')).toBe('false')
    await wrapper.find('.todo-item-menu-trigger').trigger('click')
    expect(wrapper.find('.todo-item-menu-pop').exists()).toBe(true)
    expect(wrapper.find('.todo-item-menu-trigger').attributes('aria-expanded')).toBe('true')
  })

  it('emits the matching event and closes when an action is chosen', async () => {
    const wrapper = mount(TodoItemMenu)
    await wrapper.find('.todo-item-menu-trigger').trigger('click')
    const items = wrapper.findAll('.todo-item-menu-item')
    await items[1].trigger('click') // Complete
    expect(wrapper.emitted('complete')).toEqual([[]])
    expect(wrapper.find('.todo-item-menu-pop').exists()).toBe(false)
  })

  it('renders the four expected action labels', async () => {
    const wrapper = mount(TodoItemMenu)
    await wrapper.find('.todo-item-menu-trigger').trigger('click')
    const labels = wrapper.findAll('.todo-item-menu-item').map((b) => b.text())
    expect(labels).toEqual(['Edit', 'Complete', 'Defer', 'Delete'])
  })
})
