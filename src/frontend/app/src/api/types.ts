// Hand-curated DTO types for Sprint 4 (plan-008 Phase 2).
//
// These mirror the JSON shapes the .NET API emits. The full set will be
// generated from `../../backend/artifacts/swagger.json` via
// `npm run gen-api` once the build pipeline produces the schema reliably
// (plan-008 Phase 3+); until then, the small subset we need lives here.
//
// Convention: camelCase keys, ISO-8601 timestamps as strings, GUIDs as
// strings.

// ---------- Identity / auth ----------

export interface ExternalIdentity {
  provider: string
  subject: string
}

export interface User {
  id: string
  displayName: string
  email: string
  ianaTimeZone: string
  externalIdentities: ExternalIdentity[]
  createdAt: string
  updatedAt: string
}

/** Shape of `/api/v1/auth/whoami` when the session is authenticated. */
export interface WhoamiResult {
  id: string
  displayName: string
  email: string
  ianaTimeZone: string
}

// ---------- Lists ----------

export interface TodoList {
  id: string
  ownerId: string
  name: string
  description: string | null
  colorHex: string | null
  createdAt: string
  updatedAt: string
}

export interface CreateListInput {
  name: string
  description?: string | null
  colorHex?: string | null
}

export interface UpdateListInput {
  name?: string
  description?: string | null
  colorHex?: string | null
}

// ---------- Todos ----------

export type Priority = 'None' | 'Low' | 'Medium' | 'High'

export interface Todo {
  id: string
  ownerId: string
  listId: string | null
  goalId: string | null
  title: string
  description: string | null
  isCompleted: boolean
  completedAt: string | null
  priority: Priority
  dueDate: string | null
  sortOrder: number
  deferralCount: number
  createdAt: string
  updatedAt: string
}

/** Matches backend `TodoSortBy` query string. */
export type TodoSortByField = 'CreatedAt' | 'DueDate' | 'Priority' | 'Title'

/** Matches backend `SortDirection`. */
export type TodoSortDir = 'Asc' | 'Desc'

export interface TodoFilters {
  listId?: string | null
  goalId?: string | null
  /** Passed as backend `status` query (Active | Completed | All). Default API behavior is Active only. */
  status?: 'Active' | 'Completed' | 'All'
  search?: string
  sortBy?: TodoSortByField
  sortDir?: TodoSortDir
  /** When true, only todos not assigned to a list (inbox). Backend ignores `listId`. */
  unlistedOnly?: boolean
  /** Backend `dueOn` filter (Today | Overdue | ThisWeek | Upcoming). */
  dueOn?: 'Today' | 'Overdue' | 'ThisWeek' | 'Upcoming'
}

export interface CreateTodoInput {
  title: string
  description?: string | null
  listId?: string | null
  goalId?: string | null
  priority?: Priority
  dueDate?: string | null
  sortOrder?: number
}

export interface UpdateTodoInput {
  title?: string
  description?: string | null
  priority?: Priority
  dueDate?: string | null
  listId?: string | null
  goalId?: string | null
  sortOrder?: number
}

// ---------- Goals ----------

export type GoalStatus = 'Active' | 'Achieved' | 'Abandoned'

export interface Goal {
  id: string
  ownerId?: string
  title: string
  description: string | null
  targetDate: string | null
  status: GoalStatus
  lastDecomposedAt: string | null
  /** Returned by POST /goals/{id}/decompose — IDs of todos linked after decomposition. */
  decomposedTodoIds?: string[]
  createdAt: string
  updatedAt: string
}

export interface CreateGoalInput {
  title: string
  description?: string | null
  targetDate?: string | null
}

export interface UpdateGoalInput {
  title?: string
  description?: string | null
  targetDate?: string | null
  status?: GoalStatus
}

// ---------- Today ----------

export interface TodaySnapshot {
  overdue: Todo[]
  dueToday: Todo[]
  /** Plan-001 Haiku-generated chat prompts — free-form strings. */
  suggestions?: string[]
}

// ---------- Conversations / messages ----------

export type MessageRole = 'user' | 'assistant' | 'tool' | 'system'

export interface Message {
  id: string
  conversationId: string
  role: MessageRole
  content: string
  tokensIn: number
  tokensOut: number
  toolCallsJson: string | null
  createdAt: string
}

export type ConversationType = 'Chat' | 'WeeklyReview' | 'DailyNudge' | string

/** Row returned by GET /conversations (paged summaries). */
export interface ConversationSummary {
  id: string
  /** Backend may emit enum as string (OpenAPI) or integer (default JSON). */
  type: ConversationType | number
  lastMessageAt: string
  messageCount: number
  preview: string | null
}

export interface Conversation {
  id: string
  ownerId: string
  type?: ConversationType
  startedAt: string
  lastMessageAt: string
  messages?: Message[]
  /** Optional summary payload populated by server-side agents (plan-001). */
  summary?: {
    title?: string
    wins?: string[]
    overdueCount?: number
    deferredCount?: number
    completedCount?: number
    [key: string]: unknown
  } | null
  createdAt: string
  updatedAt: string
}

export interface SendMessageInput {
  content: string
  language?: string
}

/** Standard JSON envelope for paged GET /api/v1/* list endpoints (Plan-007). */
export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  nextCursor: string | null
}

// ---------- Notification preferences ----------

export type Channel = 'Email' | 'Slack' | 'Sms'

export interface ChannelBinding {
  id: string
  notificationPreferenceId: string
  channel: Channel
  isEnabled: boolean
  address: string
  quietHoursStartLocal: string | null
  quietHoursEndLocal: string | null
  dailyCap: number
}

export interface NotificationPreference {
  id: string
  ownerId: string
  channelBindings: ChannelBinding[]
  createdAt: string
  updatedAt: string
}

export interface UpdateChannelBindingInput {
  isEnabled?: boolean
  address?: string
  quietHoursStartLocal?: string | null
  quietHoursEndLocal?: string | null
  dailyCap?: number
}

// ---------- Scheduled jobs ----------

export type ScheduledJobStatus = 'Pending' | 'Running' | 'Succeeded' | 'Failed' | 'Cancelled'

export interface ScheduledJob {
  id: string
  ownerId: string
  hangfireJobId: string | null
  jobType: string
  scheduledFor: string
  status: ScheduledJobStatus
  relatedEntityId: string | null
  createdAt: string
  updatedAt: string
}

// ---------- Streaming chat ----------

export interface ToolCall {
  id: string
  name: string
  arguments?: Record<string, unknown>
  result?: unknown
  /** Set on `tool_result` SSE when the agent includes it (e.g. ok: false for HTTP errors). */
  ok?: boolean
  summary?: string
  status: 'pending' | 'success' | 'error'
}
