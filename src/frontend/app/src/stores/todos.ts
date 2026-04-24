// Pinia store wrapping vue-query for todos (plan-008 Phase 2 + Phase 6 optimistic updates).
//
// Per ADR-008 server entities live in vue-query caches, NOT in Pinia. This
// store is a thin facade so call sites import a single hook for read +
// mutate. The actual data is owned by `@tanstack/vue-query`'s cache.
//
// Phase 6 adds optimistic updates on complete / defer / delete: the cache
// is patched synchronously via `onMutate`, the previous snapshot is stashed
// for rollback in `onError`, and `onSettled` invalidates to reconcile with
// the server.

import { computed, type ComputedRef, type Ref } from 'vue'
import { defineStore } from 'pinia'
import { useMutation, useQuery, useQueryClient } from '@tanstack/vue-query'

import endpoints from '../api/endpoints'
import type { CreateTodoInput, Todo, TodoFilters, UpdateTodoInput } from '../api/types'
import { useToast } from '../composables/useToast'
import { ApiError } from '../api/client'

export const TODOS_QUERY_KEY = ['todos'] as const
export const TODAY_QUERY_KEY = ['today'] as const

function todosKey(filters?: TodoFilters): readonly unknown[] {
  return [...TODOS_QUERY_KEY, filters ?? {}]
}

interface OptimisticContext {
  previous: Array<[readonly unknown[], Todo[] | undefined]>
}

export const useTodosStore = defineStore('todos', () => {
  const queryClient = useQueryClient()
  const toast = useToast()

  function useTodosQuery(filters?: Ref<TodoFilters | undefined> | TodoFilters) {
    const filtersRef: ComputedRef<TodoFilters | undefined> = computed(() => {
      if (filters && typeof (filters as Ref<TodoFilters | undefined>).value !== 'undefined') {
        return (filters as Ref<TodoFilters | undefined>).value
      }
      return filters as TodoFilters | undefined
    })
    return useQuery<Todo[]>({
      queryKey: computed(() => todosKey(filtersRef.value)),
      queryFn: () => endpoints.todos.list(filtersRef.value),
    })
  }

  function invalidateAll(): Promise<void> {
    return Promise.all([
      queryClient.invalidateQueries({ queryKey: TODOS_QUERY_KEY }),
      queryClient.invalidateQueries({ queryKey: TODAY_QUERY_KEY }),
    ]).then(() => undefined)
  }

  /**
   * Snapshot every currently-cached `['todos', ...]` and `['today']` query
   * so we can roll back if a mutation fails.
   */
  function snapshotTodoQueries(): OptimisticContext {
    const previous: OptimisticContext['previous'] = []
    const queries = queryClient.getQueriesData<Todo[]>({ queryKey: TODOS_QUERY_KEY })
    for (const [key, data] of queries) previous.push([key, data])
    const todayData = queryClient.getQueryData<unknown>(TODAY_QUERY_KEY)
    if (todayData !== undefined) {
      previous.push([TODAY_QUERY_KEY, todayData as Todo[] | undefined])
    }
    return { previous }
  }

  function restoreSnapshot(ctx: OptimisticContext | undefined): void {
    if (!ctx) return
    for (const [key, data] of ctx.previous) {
      queryClient.setQueryData(key, data)
    }
  }

  /** Apply a patch to every cached todos list + the today snapshot. */
  function patchAllTodos(patch: (t: Todo) => Todo | null): void {
    const queries = queryClient.getQueriesData<Todo[]>({ queryKey: TODOS_QUERY_KEY })
    for (const [key, data] of queries) {
      if (!Array.isArray(data)) continue
      const next: Todo[] = []
      for (const t of data) {
        const patched = patch(t)
        if (patched !== null) next.push(patched)
      }
      queryClient.setQueryData(key, next)
    }
    const today = queryClient.getQueryData<{ overdue: Todo[]; dueToday: Todo[] }>(TODAY_QUERY_KEY)
    if (today) {
      const mapList = (list: Todo[] | undefined): Todo[] => {
        if (!list) return []
        const next: Todo[] = []
        for (const t of list) {
          const patched = patch(t)
          if (patched !== null) next.push(patched)
        }
        return next
      }
      queryClient.setQueryData(TODAY_QUERY_KEY, {
        ...today,
        overdue: mapList(today.overdue),
        dueToday: mapList(today.dueToday),
      })
    }
  }

  function describeError(err: unknown, fallback: string): string {
    if (err instanceof ApiError) return err.title ?? err.detail ?? err.message ?? fallback
    if (err instanceof Error) return err.message || fallback
    return fallback
  }

  const createMutation = useMutation({
    mutationFn: (input: CreateTodoInput) => endpoints.todos.create(input),
    onError: (err) => {
      toast.show({ message: describeError(err, 'Failed to create todo.'), variant: 'danger' })
    },
    onSettled: () => invalidateAll(),
  })

  const updateMutation = useMutation({
    mutationFn: (input: { todoId: string } & UpdateTodoInput) => endpoints.todos.update(input),
    onError: (err) => {
      toast.show({ message: describeError(err, 'Failed to update todo.'), variant: 'danger' })
    },
    onSettled: () => invalidateAll(),
  })

  const completeMutation = useMutation<Todo, Error, string, OptimisticContext>({
    mutationFn: (todoId: string) => endpoints.todos.complete({ todoId }),
    onMutate: async (todoId) => {
      await queryClient.cancelQueries({ queryKey: TODOS_QUERY_KEY })
      await queryClient.cancelQueries({ queryKey: TODAY_QUERY_KEY })
      const ctx = snapshotTodoQueries()
      const completedAt = new Date().toISOString()
      patchAllTodos((t) =>
        t.id === todoId ? { ...t, isCompleted: true, completedAt } : t,
      )
      return ctx
    },
    onError: (err, _vars, ctx) => {
      restoreSnapshot(ctx)
      toast.show({ message: describeError(err, 'Failed to complete todo.'), variant: 'danger' })
    },
    onSettled: () => invalidateAll(),
  })

  const deferMutation = useMutation<
    Todo,
    Error,
    { todoId: string; until?: string | null },
    OptimisticContext
  >({
    mutationFn: (params) => endpoints.todos.defer(params),
    onMutate: async ({ todoId, until }) => {
      await queryClient.cancelQueries({ queryKey: TODOS_QUERY_KEY })
      await queryClient.cancelQueries({ queryKey: TODAY_QUERY_KEY })
      const ctx = snapshotTodoQueries()
      patchAllTodos((t) =>
        t.id === todoId
          ? {
              ...t,
              dueDate: until ?? t.dueDate,
              deferralCount: (t.deferralCount ?? 0) + 1,
            }
          : t,
      )
      return ctx
    },
    onError: (err, _vars, ctx) => {
      restoreSnapshot(ctx)
      toast.show({ message: describeError(err, 'Failed to defer todo.'), variant: 'danger' })
    },
    onSettled: () => invalidateAll(),
  })

  const deleteMutation = useMutation<void, Error, string, OptimisticContext>({
    mutationFn: (todoId: string) => endpoints.todos.delete({ todoId }),
    onMutate: async (todoId) => {
      await queryClient.cancelQueries({ queryKey: TODOS_QUERY_KEY })
      await queryClient.cancelQueries({ queryKey: TODAY_QUERY_KEY })
      const ctx = snapshotTodoQueries()
      patchAllTodos((t) => (t.id === todoId ? null : t))
      return ctx
    },
    onError: (err, _vars, ctx) => {
      restoreSnapshot(ctx)
      toast.show({ message: describeError(err, 'Failed to delete todo.'), variant: 'danger' })
    },
    onSettled: () => invalidateAll(),
  })

  return {
    useTodosQuery,
    invalidateAll,
    create: createMutation,
    update: updateMutation,
    complete: completeMutation,
    defer: deferMutation,
    delete: deleteMutation,
  }
})
