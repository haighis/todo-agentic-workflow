import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import RailCard from './RailCard.vue'
import DesktopRail from './DesktopRail.vue'

describe('RailCard.vue', () => {
  it('renders .rail-card with title + body slots', () => {
    const wrapper = mount(RailCard, {
      slots: { title: 'Streak', body: '5-day walking streak.' },
    })
    expect(wrapper.classes()).toContain('rail-card')
    expect(wrapper.find('.rail-card-title').text()).toBe('Streak')
    expect(wrapper.find('.rail-card-body').text()).toBe('5-day walking streak.')
  })

  it('adds the tinted modifier when tinted=true', () => {
    const wrapper = mount(RailCard, { props: { tinted: true } })
    expect(wrapper.classes()).toContain('rail-card--tinted')
  })
})

describe('DesktopRail.vue', () => {
  it('renders an <aside> with .desk-rail around the default slot', () => {
    const wrapper = mount(DesktopRail, {
      slots: { default: '<div data-test="card"/>' },
    })
    expect(wrapper.element.tagName).toBe('ASIDE')
    expect(wrapper.classes()).toContain('desk-rail')
    expect(wrapper.find('[data-test="card"]').exists()).toBe(true)
  })
})
