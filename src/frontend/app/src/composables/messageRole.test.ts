import { describe, expect, it } from 'vitest'

import { isUserMessageRole } from './messageRole'

describe('isUserMessageRole', () => {
  it('treats numeric 0 and string user as user', () => {
    expect(isUserMessageRole(0 as never)).toBe(true)
    expect(isUserMessageRole('user' as never)).toBe(true)
    expect(isUserMessageRole('User' as never)).toBe(true)
  })

  it('treats assistant and 1 as non-user', () => {
    expect(isUserMessageRole(1 as never)).toBe(false)
    expect(isUserMessageRole('assistant' as never)).toBe(false)
  })
})
