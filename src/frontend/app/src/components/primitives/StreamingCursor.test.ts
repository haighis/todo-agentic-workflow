import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import StreamingCursor from './StreamingCursor.vue'

describe('StreamingCursor.vue', () => {
  it('renders the streaming-cursor span', () => {
    const wrapper = mount(StreamingCursor)
    expect(wrapper.classes()).toContain('streaming-cursor')
    expect(wrapper.element.tagName).toBe('SPAN')
  })

  it('is aria-hidden so screen readers do not announce the caret', () => {
    const wrapper = mount(StreamingCursor)
    expect(wrapper.attributes('aria-hidden')).toBe('true')
  })
})
