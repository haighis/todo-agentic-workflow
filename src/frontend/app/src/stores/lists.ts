// Pinia store wrapping vue-query for lists (plan-008 Phase 2).
// See `todos.ts` for the same pattern + caveats.

import { defineStore } from 'pinia'
import { useMutation, useQuery, useQueryClient } from '@tanstack/vue-query'

import endpoints from '../api/endpoints'
import type { CreateListInput, TodoList, UpdateListInput } from '../api/types'

export const LISTS_QUERY_KEY = ['lists'] as const

export const useListsStore = defineStore('lists', () => {
  const queryClient = useQueryClient()

  function useListsQuery() {
    return useQuery<TodoList[]>({
      queryKey: LISTS_QUERY_KEY,
      queryFn: () => endpoints.lists.list(),
    })
  }

  function invalidateAll(): Promise<void> {
    return queryClient.invalidateQueries({ queryKey: LISTS_QUERY_KEY }).then(() => undefined)
  }

  const createMutation = useMutation({
    mutationFn: (input: CreateListInput) => endpoints.lists.create(input),
    onSuccess: () => invalidateAll(),
  })

  const updateMutation = useMutation({
    mutationFn: (input: { listId: string } & UpdateListInput) => endpoints.lists.update(input),
    onSuccess: () => invalidateAll(),
  })

  const deleteMutation = useMutation({
    mutationFn: (listId: string) => endpoints.lists.delete({ listId }),
    onSuccess: () => invalidateAll(),
  })

  return {
    useListsQuery,
    invalidateAll,
    create: createMutation,
    update: updateMutation,
    delete: deleteMutation,
  }
})
