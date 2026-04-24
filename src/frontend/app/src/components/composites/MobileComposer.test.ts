import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import MobileComposer from './MobileComposer.vue'

describe('MobileComposer.vue', () => {
  it('renders the composer shell with input + send button', () => {
    const wrapper = mount(MobileComposer)
    expect(wrapper.find('.composer').exists()).toBe(true)
    expect(wrapper.find('.composer-inner').exists()).toBe(true)
    expect(wrapper.find('.composer-input').exists()).toBe(true)
    expect(wrapper.find('.composer-btn--send').exists()).toBe(true)
  })

  it('two-way binds via v-model', async () => {
    const wrapper = mount(MobileComposer, { props: { modelValue: 'hi' } })
    const input = wrapper.find<HTMLInputElement>('input.composer-input')
    expect(input.element.value).toBe('hi')
    await input.setValue('hello')
    expect(wrapper.emitted('update:modelValue')?.[0]).toEqual(['hello'])
  })

  it('emits submit with current value when form submits', async () => {
    const wrapper = mount(MobileComposer, { props: { modelValue: 'go' } })
    await wrapper.find('form').trigger('submit')
    expect(wrapper.emitted('submit')?.[0]).toEqual(['go'])
  })

  it('renders the leading slot before the input', () => {
    const wrapper = mount(MobileComposer, {
      slots: { leading: '<button data-test="leading" type="button"/>' },
    })
    expect(wrapper.find('[data-test="leading"]').exists()).toBe(true)
  })
})
