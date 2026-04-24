import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import Avatar from './Avatar.vue'

describe('Avatar.vue', () => {
  it('renders initials fallback when imageUrl is not provided', () => {
    const wrapper = mount(Avatar, { props: { name: 'Isobel Haigh' } })
    expect(wrapper.classes()).toContain('avatar')
    expect(wrapper.classes()).toContain('avatar--md')
    expect(wrapper.text()).toBe('IH')
    expect(wrapper.find('img').exists()).toBe(false)
  })

  it('renders an <img> with alt=name when imageUrl is provided', () => {
    const wrapper = mount(Avatar, {
      props: { name: 'Violet', imageUrl: 'https://example.com/v.png' },
    })
    const img = wrapper.find('img')
    expect(img.exists()).toBe(true)
    expect(img.attributes('src')).toBe('https://example.com/v.png')
    expect(img.attributes('alt')).toBe('Violet')
  })

  it('applies the sm size modifier', () => {
    const wrapper = mount(Avatar, { props: { name: 'Ada', size: 'sm' } })
    expect(wrapper.classes()).toContain('avatar--sm')
    expect(wrapper.classes()).not.toContain('avatar--md')
  })
})
