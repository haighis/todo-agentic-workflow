import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import ReviewScreen from './ReviewScreen.vue'

describe('ReviewScreen.vue', () => {
  it('renders .review-screen and places title into an <h1>', () => {
    const wrapper = mount(ReviewScreen, {
      slots: {
        eyebrow: 'Week 42',
        title: 'A <em>quiet</em> week',
      },
    })
    expect(wrapper.classes()).toContain('review-screen')
    expect(wrapper.find('.review-eyebrow').text()).toBe('Week 42')
    const h1 = wrapper.find('h1.review-title')
    expect(h1.exists()).toBe(true)
    expect(h1.html()).toContain('<em>quiet</em>')
  })

  it('renders optional sections only when slot provided', () => {
    const bare = mount(ReviewScreen, { slots: { title: 'Hi' } })
    expect(bare.find('.review-quote').exists()).toBe(false)
    expect(bare.find('.review-stats').exists()).toBe(false)

    const full = mount(ReviewScreen, {
      slots: {
        title: 'Hi',
        quote: 'Three slipped.',
        stats: '<div data-test="stat"/>',
      },
    })
    expect(full.find('.review-quote').text()).toBe('Three slipped.')
    expect(full.find('.review-stats [data-test="stat"]').exists()).toBe(true)
  })
})
