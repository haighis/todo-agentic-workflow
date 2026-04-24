/**
 * Plan-004 T38 — semantic-HTML audit.
 *
 * Walks every component that has a designated heading level per
 * ADR-004 §5 and asserts the correct element is rendered. Also
 * sweeps the composite + shell trees to catch any regressions where
 * a <div> would be used instead of a real heading.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'

import ReviewScreen from './composites/ReviewScreen.vue'
import ListSection from './composites/ListSection.vue'
import NudgeCard from './composites/NudgeCard.vue'
import NudgeScroll from './composites/NudgeScroll.vue'

import MobileShell from './shells/MobileShell.vue'
import DesktopShell from './shells/DesktopShell.vue'
import TabBar from './shells/TabBar.vue'

describe('semantic HTML headings (plan-004 T38)', () => {
  it('ReviewScreen title renders as <h1>', () => {
    const wrapper = mount(ReviewScreen, { slots: { title: 'Hello' } })
    const h1 = wrapper.find('h1')
    expect(h1.exists()).toBe(true)
    expect(h1.classes()).toContain('review-title')
  })

  it('ListSection title renders as <h2>', () => {
    const wrapper = mount(ListSection, { props: { title: 'Today', count: 3 } })
    const h2 = wrapper.find('h2')
    expect(h2.exists()).toBe(true)
    expect(h2.text()).toBe('Today')
    expect(wrapper.find('h1').exists()).toBe(false)
    expect(wrapper.find('h3').exists()).toBe(false)
  })

  it('NudgeCard title renders as <h4>', () => {
    const wrapper = mount(NudgeCard, { slots: { title: 'Pick a venue' } })
    const h4 = wrapper.find('h4')
    expect(h4.exists()).toBe(true)
    expect(h4.classes()).toContain('nudge-card-title')
  })

  it('NudgeScroll section label renders as <h4>', () => {
    const wrapper = mount(NudgeScroll, { props: { title: 'For you' } })
    expect(wrapper.find('h4').text()).toBe('For you')
  })
})

describe('shell semantics (plan-004 T38)', () => {
  it('MobileShell uses <header> for the top strip', () => {
    const wrapper = mount(MobileShell, {
      slots: { 'header-title': 'Morning', default: 'body' },
    })
    const header = wrapper.find('header.app-top')
    expect(header.exists()).toBe(true)
    // Shell itself owns no heading element — title styling is 15px
    // display copy, not a page landmark, so we keep it a div.
    expect(wrapper.find('header h1').exists()).toBe(false)
  })

  it('DesktopShell renders <aside> + center column (.desk-main)', () => {
    const wrapper = mount(DesktopShell, {
      slots: { sidebar: 'nav', main: 'body', rail: 'rail' },
    })
    expect(wrapper.find('aside.desk-side').exists()).toBe(true)
    expect(wrapper.find('div.desk-main').exists()).toBe(true)
  })

  it('TabBar renders <button> elements inside a <nav>', () => {
    const wrapper = mount(TabBar, {
      props: {
        items: [
          { id: 'a', label: 'One' },
          { id: 'b', label: 'Two' },
        ],
        active: 'a',
      },
    })
    expect(wrapper.find('nav.tabbar').exists()).toBe(true)
    const buttons = wrapper.findAll('button.tabbar-item')
    expect(buttons).toHaveLength(2)
    expect(buttons[0].attributes('aria-current')).toBe('page')
    expect(buttons[1].attributes('aria-current')).toBeUndefined()
  })
})
