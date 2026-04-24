import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import AddListInline from './AddListInline.vue'

describe('AddListInline.vue', () => {
  it('emits create and clears on Enter', async () => {
    const wrapper = mount(AddListInline)
    const input = wrapper.find('input')
    await input.setValue('Groceries')
    await input.trigger('keydown', { key: 'Enter' })
    expect(wrapper.emitted('create')).toEqual([['Groceries']])
    expect((input.element as HTMLInputElement).value).toBe('')
  })

  it('does not emit when the input is empty/whitespace', async () => {
    const wrapper = mount(AddListInline)
    const input = wrapper.find('input')
    await input.setValue('   ')
    await input.trigger('keydown', { key: 'Enter' })
    expect(wrapper.emitted('create')).toBeUndefined()
  })

  it('emits create when the submit button is clicked', async () => {
    const wrapper = mount(AddListInline, { props: { ariaLabel: 'Add goal' } })
    await wrapper.find('input').setValue('Plan week')
    await wrapper.find('button').trigger('click')
    expect(wrapper.emitted('create')).toEqual([['Plan week']])
  })
})
