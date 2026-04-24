// Typed wrappers for every endpoint group consumed by the frontend
// (plan-008 Phase 2). Each wrapper takes a params object and returns a
// `Promise<T>` so call sites never construct URLs by hand.
//
// The wrappers route through `apiFetch` which adds:
//   - cookie auth (`credentials: 'include'`)
//   - JSON serialization
//   - ProblemDetails -> ApiError parsing
//   - 401 -> `auth:unauthorized` event dispatch
//
// In Phase 3 the inline DTO imports will be swapped for generated types
// from `./generated/schema.ts`. The wrapper signatures should not change.

import { apiFetch } from './client'
import type {
  ChannelBinding,
  Conversation,
  ConversationSummary,
  CreateGoalInput,
  CreateListInput,
  CreateTodoInput,
  Goal,
  Message,
  NotificationPreference,
  PagedResult,
  ScheduledJob,
  SendMessageInput,
  TodaySnapshot,
  Todo,
  TodoFilters,
  TodoList,
  UpdateChannelBindingInput,
  UpdateGoalInput,
  UpdateListInput,
  UpdateTodoInput,
  User,
  WhoamiResult,
} from './types'

// ---------- /me ----------

export const me = {
  get: () => apiFetch<User>('/api/v1/me'),
  /** PATCH-style profile update used by `/auth/complete-profile`. */
  update: (input: { displayName?: string; ianaTimeZone?: string }) =>
    apiFetch<User>('/api/v1/me', { method: 'PATCH', body: input }),
}

// ---------- /auth ----------

export const auth = {
  whoami: () => apiFetch<WhoamiResult>('/api/v1/auth/whoami'),
  /** Backend route is POST /auth/logout (not under /api/v1). */
  logout: () => apiFetch<void>('/auth/logout', { method: 'POST' }),
  /** OAuth login — browser navigates to backend /auth/login/{provider}. */
  loginUrl: (provider: 'Auth0', returnUrl?: string) => {
    const qs = returnUrl ? `?returnUrl=${encodeURIComponent(returnUrl)}` : ''
    return `/auth/login/${provider}${qs}`
  },
}

// ---------- /lists ----------

export const lists = {
  list: async () => {
    const envelope = await apiFetch<PagedResult<TodoList>>('/api/v1/lists?page=1&pageSize=100')
    return envelope.items
  },
  get: (params: { listId: string }) =>
    apiFetch<TodoList>(`/api/v1/lists/${encodeURIComponent(params.listId)}`),
  create: (input: CreateListInput) =>
    apiFetch<TodoList>('/api/v1/lists', { method: 'POST', body: input }),
  update: (params: { listId: string } & UpdateListInput) => {
    const { listId, ...body } = params
    return apiFetch<TodoList>(`/api/v1/lists/${encodeURIComponent(listId)}`, {
      method: 'PATCH',
      body,
    })
  },
  delete: (params: { listId: string }) =>
    apiFetch<void>(`/api/v1/lists/${encodeURIComponent(params.listId)}`, { method: 'DELETE' }),
}

// ---------- /todos ----------

function buildTodoQuery(filters: TodoFilters | undefined): string {
  const qs = new URLSearchParams()
  qs.set('page', '1')
  qs.set('pageSize', '100')
  if (!filters) return `?${qs}`
  if (filters.unlistedOnly === true) qs.set('unlistedOnly', 'true')
  if (filters.listId !== undefined && filters.listId !== null && filters.unlistedOnly !== true) {
    qs.set('listId', filters.listId)
  }
  if (filters.goalId !== undefined && filters.goalId !== null) qs.set('goalId', filters.goalId)
  if (filters.status !== undefined) qs.set('status', filters.status)
  if (filters.search) qs.set('search', filters.search)
  if (filters.sortBy) qs.set('sortBy', filters.sortBy)
  if (filters.sortDir) qs.set('sortDir', filters.sortDir)
  if (filters.dueOn) qs.set('dueOn', filters.dueOn)
  return `?${qs}`
}

async function fetchTodoItems(filters?: TodoFilters): Promise<Todo[]> {
  const envelope = await apiFetch<PagedResult<Todo>>(`/api/v1/todos${buildTodoQuery(filters)}`)
  return envelope.items
}

export const todos = {
  list: (filters?: TodoFilters) => fetchTodoItems(filters),
  get: (params: { todoId: string }) =>
    apiFetch<Todo>(`/api/v1/todos/${encodeURIComponent(params.todoId)}`),
  create: (input: CreateTodoInput) =>
    apiFetch<Todo>('/api/v1/todos', { method: 'POST', body: input }),
  update: (params: { todoId: string } & UpdateTodoInput) => {
    const { todoId, ...body } = params
    return apiFetch<Todo>(`/api/v1/todos/${encodeURIComponent(todoId)}`, {
      method: 'PATCH',
      body,
    })
  },
  complete: (params: { todoId: string }) =>
    apiFetch<Todo>(`/api/v1/todos/${encodeURIComponent(params.todoId)}/complete`, {
      method: 'POST',
    }),
  defer: (params: { todoId: string; until?: string | null }) =>
    apiFetch<Todo>(`/api/v1/todos/${encodeURIComponent(params.todoId)}/defer`, {
      method: 'POST',
      body: { until: params.until ?? null },
    }),
  delete: (params: { todoId: string }) =>
    apiFetch<void>(`/api/v1/todos/${encodeURIComponent(params.todoId)}`, { method: 'DELETE' }),
}

// ---------- /goals ----------

export const goals = {
  list: async () => {
    const envelope = await apiFetch<PagedResult<Goal>>('/api/v1/goals?page=1&pageSize=100')
    return envelope.items
  },
  get: (params: { goalId: string }) =>
    apiFetch<Goal>(`/api/v1/goals/${encodeURIComponent(params.goalId)}`),
  create: (input: CreateGoalInput) =>
    apiFetch<Goal>('/api/v1/goals', { method: 'POST', body: input }),
  update: (params: { goalId: string } & UpdateGoalInput) => {
    const { goalId, ...body } = params
    return apiFetch<Goal>(`/api/v1/goals/${encodeURIComponent(goalId)}`, {
      method: 'PATCH',
      body,
    })
  },
  delete: (params: { goalId: string }) =>
    apiFetch<void>(`/api/v1/goals/${encodeURIComponent(params.goalId)}`, { method: 'DELETE' }),
  decompose: (params: { goalId: string }) =>
    apiFetch<Goal>(`/api/v1/goals/${encodeURIComponent(params.goalId)}/decompose`, {
      method: 'POST',
    }),
}

// ---------- /today ----------

export const today = {
  get: () => apiFetch<TodaySnapshot>('/api/v1/today'),
}

// ---------- /conversations ----------

export interface ListConversationsParams {
  type?: string
  pageSize?: number
}

function buildConversationsQuery(params: ListConversationsParams | undefined): string {
  const qs = new URLSearchParams()
  qs.set('page', '1')
  qs.set('pageSize', String(params?.pageSize ?? 50))
  // `type` is reserved for when the backend filters summaries — forwarded today for forward-compat.
  if (params?.type) qs.set('type', params.type)
  return `?${qs}`
}

export interface CreateConversationInput {
  type?: string
}

export const conversations = {
  list: async (params?: ListConversationsParams) => {
    const envelope = await apiFetch<PagedResult<ConversationSummary>>(
      `/api/v1/conversations${buildConversationsQuery(params)}`,
    )
    return envelope.items
  },
  get: (params: { conversationId: string }) =>
    apiFetch<Conversation>(`/api/v1/conversations/${encodeURIComponent(params.conversationId)}`),
  create: (input?: CreateConversationInput) =>
    apiFetch<Conversation>('/api/v1/conversations', {
      method: 'POST',
      body: input ?? null,
    }),
  /** Non-streaming send — for tests / fallback. The streaming path is `useChatStream`. */
  sendMessage: (params: { conversationId: string } & SendMessageInput) => {
    const { conversationId, ...body } = params
    return apiFetch<Message>(
      `/api/v1/conversations/${encodeURIComponent(conversationId)}/messages`,
      { method: 'POST', body },
    )
  },
}

// ---------- /notification-preferences ----------

export const notificationPreferences = {
  get: () => apiFetch<NotificationPreference>('/api/v1/notification-preferences'),
  updateChannel: (params: { channelBindingId: string } & UpdateChannelBindingInput) => {
    const { channelBindingId, ...body } = params
    return apiFetch<ChannelBinding>(
      `/api/v1/notification-preferences/channels/${encodeURIComponent(channelBindingId)}`,
      { method: 'PATCH', body },
    )
  },
  testDelivery: (params: { channelBindingId: string }) =>
    apiFetch<void>(
      `/api/v1/notification-preferences/channels/${encodeURIComponent(params.channelBindingId)}/test`,
      { method: 'POST' },
    ),
  /** Static URL — the user navigates here; the backend initiates the OAuth round-trip. */
  slackOAuthUrl: () => '/api/v1/notification-preferences/channels/slack/oauth/start',
  startSmsVerification: (params: { channelBindingId: string; phoneNumber: string }) =>
    apiFetch<{ verificationId: string }>(
      `/api/v1/notification-preferences/channels/${encodeURIComponent(params.channelBindingId)}/verify/start`,
      { method: 'POST', body: { phoneNumber: params.phoneNumber } },
    ),
  confirmSmsVerification: (params: { channelBindingId: string; code: string }) =>
    apiFetch<ChannelBinding>(
      `/api/v1/notification-preferences/channels/${encodeURIComponent(params.channelBindingId)}/verify/confirm`,
      { method: 'POST', body: { code: params.code } },
    ),
}

// ---------- /scheduled-jobs ----------

export const scheduledJobs = {
  list: async () => {
    const envelope = await apiFetch<PagedResult<ScheduledJob>>('/api/v1/scheduled-jobs?page=1&pageSize=100')
    return envelope.items
  },
  get: (params: { jobId: string }) =>
    apiFetch<ScheduledJob>(`/api/v1/scheduled-jobs/${encodeURIComponent(params.jobId)}`),
  cancel: (params: { jobId: string }) =>
    apiFetch<ScheduledJob>(`/api/v1/scheduled-jobs/${encodeURIComponent(params.jobId)}/cancel`, {
      method: 'POST',
    }),
}

// Convenience aggregate so call sites can import a single object.
export const endpoints = {
  me,
  auth,
  lists,
  todos,
  goals,
  today,
  conversations,
  notificationPreferences,
  scheduledJobs,
}

export default endpoints
