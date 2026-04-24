import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import NudgeCard from './NudgeCard.vue'
import NudgeScroll from './NudgeScroll.vue'

describe('NudgeCard.vue', () => {
  it('renders all four slots into their named sockets', () => {
    const wrapper = mount(NudgeCard, {
      slots: {
        label: 'Stale',
        title: 'Investor update',
        body: 'Deferred 3 times.',
        foot: '<button data-test="act"/>',
      },
    })
    expect(wrapper.classes()).toContain('nudge-card')
    expect(wrapper.find('.nudge-card-label').text()).toBe('Stale')
    expect(wrapper.find('.nudge-card-title').text()).toBe('Investor update')
    expect(wrapper.find('.nudge-card-body').text()).toBe('Deferred 3 times.')
    expect(wrapper.find('[data-test="act"]').exists()).toBe(true)
  })

  it('adds the tinted modifier when tinted=true', () => {
    const wrapper = mount(NudgeCard, { props: { tinted: true } })
    expect(wrapper.classes()).toContain('nudge-card--tinted')
  })
})

describe('NudgeScroll.vue', () => {
  it('renders the section shell and default slot', () => {
    const wrapper = mount(NudgeScroll, {
      props: { title: 'For you' },
      slots: { default: '<div data-test="card"/>' },
    })
    expect(wrapper.find('.nudge-section').exists()).toBe(true)
    expect(wrapper.find('.nudge-scroll').exists()).toBe(true)
    expect(wrapper.find('h4').text()).toBe('For you')
    expect(wrapper.find('[data-test="card"]').exists()).toBe(true)
  })
})
