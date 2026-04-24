import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import DesktopComposer from './DesktopComposer.vue'

describe('DesktopComposer.vue', () => {
  it('renders the .desk-composer shell with a textarea', () => {
    const wrapper = mount(DesktopComposer)
    expect(wrapper.find('.desk-composer').exists()).toBe(true)
    expect(wrapper.find('.desk-composer-inner').exists()).toBe(true)
    expect(wrapper.find('textarea.desk-composer-input').exists()).toBe(true)
  })

  it('two-way binds via v-model', async () => {
    const wrapper = mount(DesktopComposer, { props: { modelValue: 'draft' } })
    const ta = wrapper.find<HTMLTextAreaElement>('textarea')
    expect(ta.element.value).toBe('draft')
    await ta.setValue('updated')
    expect(wrapper.emitted('update:modelValue')?.[0]).toEqual(['updated'])
  })

  it('emits submit on Enter (no shift)', async () => {
    const wrapper = mount(DesktopComposer, { props: { modelValue: 'hi' } })
    await wrapper.find('textarea').trigger('keydown', { key: 'Enter', shiftKey: false })
    expect(wrapper.emitted('submit')?.[0]).toEqual(['hi'])
  })

  it('does NOT emit submit on Shift+Enter', async () => {
    const wrapper = mount(DesktopComposer, { props: { modelValue: 'hi' } })
    await wrapper.find('textarea').trigger('keydown', { key: 'Enter', shiftKey: true })
    expect(wrapper.emitted('submit')).toBeUndefined()
  })
})
