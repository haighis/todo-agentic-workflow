import type { QueryClient } from '@tanstack/vue-query'

import { GOALS_QUERY_KEY } from '../stores/goals'
import { LISTS_QUERY_KEY } from '../stores/lists'
import { TODOS_QUERY_KEY, TODAY_QUERY_KEY } from '../stores/todos'

const TODO_DETAIL_PREFIX = ['todo'] as const

const TODO_TOOLS = new Set([
  'create_todo',
  'update_todo',
  'complete_todo',
  'defer_todo',
  'delete_todo',
])

const LIST_TOOLS = new Set(['create_list'])

const GOAL_TOOLS = new Set(['create_goal', 'decompose_goal'])

/**
 * When the agent tool HTTP call succeeded, refetch client caches so the SPA
 * (lists, goals, today, list views) matches server state without a manual refresh.
 */
export function invalidateQueriesForAgentTool(
  client: QueryClient,
  toolName: string,
  options: { ok: boolean }
): void {
  if (!options.ok) {
    return
  }

  const tasks: Array<ReturnType<QueryClient['invalidateQueries']>> = []

  if (TODO_TOOLS.has(toolName) || toolName === 'decompose_goal') {
    tasks.push(client.invalidateQueries({ queryKey: TODOS_QUERY_KEY }))
    tasks.push(client.invalidateQueries({ queryKey: TODAY_QUERY_KEY }))
    tasks.push(client.invalidateQueries({ queryKey: TODO_DETAIL_PREFIX }))
  }
  if (GOAL_TOOLS.has(toolName)) {
    tasks.push(client.invalidateQueries({ queryKey: GOALS_QUERY_KEY }))
  }
  if (LIST_TOOLS.has(toolName)) {
    tasks.push(client.invalidateQueries({ queryKey: LISTS_QUERY_KEY }))
  }

  if (tasks.length) {
    void Promise.all(tasks).catch(() => {
      // Fire-and-forget; refetch best-effort.
    })
  }
}
