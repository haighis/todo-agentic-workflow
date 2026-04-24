import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import DeferralHint from './DeferralHint.vue'

describe('DeferralHint.vue', () => {
  it('renders nothing when deferralCount is 0', () => {
    const wrapper = mount(DeferralHint, { props: { deferralCount: 0 } })
    expect(wrapper.find('.deferral-hint').exists()).toBe(false)
  })

  it('renders the singular form for count of 1', () => {
    const wrapper = mount(DeferralHint, { props: { deferralCount: 1 } })
    expect(wrapper.text()).toBe("You've deferred this 1 time.")
  })

  it('renders the plural form for count > 1', () => {
    const wrapper = mount(DeferralHint, { props: { deferralCount: 3 } })
    expect(wrapper.text()).toBe("You've deferred this 3 times.")
  })
})
