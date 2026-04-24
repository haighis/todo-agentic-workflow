// Test factories for Violet's frontend unit + component tests.
//
// Each factory returns a plain object shaped like the JSON the .NET API will
// emit (camelCase keys, ISO-8601 timestamps, string GUID ids). The factories
// mirror the Python sidecar factories at `src/agent/tests/factories/`.
//
// Types are inferred via `ReturnType<typeof factory>` — plan-007 will
// eventually generate canonical DTO types from the OpenAPI schema, at which
// point tests can swap those types in.

import { faker, Faker, en } from '@faker-js/faker'

/**
 * Seed `faker` off the current Vitest test name (when available) so repeated
 * runs of the same test produce stable randomized values while different
 * tests still vary.
 */
function seededFaker(): Faker {
  // `expect` is exposed as a Vitest global; `getState()` is typed as optional
  // so we guard against the non-test context (e.g. eager module loads).
  const name =
    (
      globalThis as { expect?: { getState?: () => { currentTestName?: string } } }
    ).expect?.getState?.()?.currentTestName ?? 'default'
  const instance = new Faker({ locale: [en] })
  // `faker.seed` accepts a number; hash the string deterministically.
  let hash = 0
  for (let i = 0; i < name.length; i++) {
    hash = (hash * 31 + name.charCodeAt(i)) | 0
  }
  instance.seed(hash >>> 0)
  return instance
}

function nowIso(): string {
  return new Date().toISOString()
}

function uuid(): string {
  return faker.string.uuid()
}

export function user(overrides: Partial<Record<string, unknown>> = {}) {
  const f = seededFaker()
  const now = nowIso()
  return {
    id: f.string.uuid(),
    displayName: f.person.fullName(),
    email: f.internet.email(),
    ianaTimeZone: 'UTC',
    externalIdentities: [] as unknown[],
    createdAt: now,
    updatedAt: now,
    ...overrides,
  }
}

export function todoList(overrides: Partial<Record<string, unknown>> = {}) {
  const f = seededFaker()
  const now = nowIso()
  return {
    id: f.string.uuid(),
    ownerId: uuid(),
    name: f.commerce.productName(),
    description: f.lorem.sentence(),
    colorHex: f.color.rgb({ format: 'hex', casing: 'upper' }),
    createdAt: now,
    updatedAt: now,
    ...overrides,
  }
}

export function todo(overrides: Partial<Record<string, unknown>> = {}) {
  const f = seededFaker()
  const now = nowIso()
  return {
    id: f.string.uuid(),
    ownerId: uuid(),
    listId: null as string | null,
    goalId: null as string | null,
    title: f.lorem.sentence({ min: 3, max: 6 }).replace(/\.$/, ''),
    description: f.lorem.sentence(),
    isCompleted: false,
    completedAt: null as string | null,
    priority: 'None',
    dueDate: null as string | null,
    sortOrder: f.number.int({ min: 0, max: 1000 }),
    deferralCount: 0,
    createdAt: now,
    updatedAt: now,
    ...overrides,
  }
}

export function goal(overrides: Partial<Record<string, unknown>> = {}) {
  const f = seededFaker()
  const now = nowIso()
  return {
    id: f.string.uuid(),
    ownerId: uuid(),
    title: f.company.catchPhrase(),
    description: f.lorem.sentence(),
    targetDate: null as string | null,
    status: 'Active',
    lastDecomposedAt: null as string | null,
    createdAt: now,
    updatedAt: now,
    ...overrides,
  }
}

export function conversation(overrides: Partial<Record<string, unknown>> = {}) {
  const now = nowIso()
  return {
    id: uuid(),
    ownerId: uuid(),
    type: 'Chat',
    startedAt: now,
    lastMessageAt: now,
    messages: [] as unknown[],
    createdAt: now,
    updatedAt: now,
    ...overrides,
  }
}

export function conversationSummary(overrides: Partial<Record<string, unknown>> = {}) {
  const now = nowIso()
  return {
    id: uuid(),
    type: 'Chat',
    lastMessageAt: now,
    messageCount: 0,
    preview: null as string | null,
    ...overrides,
  }
}

export function message(overrides: Partial<Record<string, unknown>> = {}) {
  const f = seededFaker()
  return {
    id: f.string.uuid(),
    conversationId: uuid(),
    role: 'user',
    content: f.lorem.paragraph(),
    tokensIn: 0,
    tokensOut: 0,
    toolCallsJson: null as string | null,
    createdAt: nowIso(),
    ...overrides,
  }
}

export function notificationPreference(overrides: Partial<Record<string, unknown>> = {}) {
  const now = nowIso()
  return {
    id: uuid(),
    ownerId: uuid(),
    channelBindings: [] as unknown[],
    createdAt: now,
    updatedAt: now,
    ...overrides,
  }
}

export function channelBinding(overrides: Partial<Record<string, unknown>> = {}) {
  const f = seededFaker()
  return {
    id: f.string.uuid(),
    notificationPreferenceId: uuid(),
    channel: 'Email',
    isEnabled: true,
    address: f.internet.email(),
    quietHoursStartLocal: null as string | null,
    quietHoursEndLocal: null as string | null,
    dailyCap: 10,
    ...overrides,
  }
}

export function scheduledJob(overrides: Partial<Record<string, unknown>> = {}) {
  const now = nowIso()
  return {
    id: uuid(),
    ownerId: uuid(),
    hangfireJobId: null as string | null,
    jobType: 'Reminder',
    scheduledFor: now,
    status: 'Pending',
    relatedEntityId: null as string | null,
    createdAt: now,
    updatedAt: now,
    ...overrides,
  }
}

export type User = ReturnType<typeof user>
export type TodoList = ReturnType<typeof todoList>
export type Todo = ReturnType<typeof todo>
export type Goal = ReturnType<typeof goal>
export type Conversation = ReturnType<typeof conversation>
export type Message = ReturnType<typeof message>
export type NotificationPreference = ReturnType<typeof notificationPreference>
export type ChannelBinding = ReturnType<typeof channelBinding>
export type ScheduledJob = ReturnType<typeof scheduledJob>
