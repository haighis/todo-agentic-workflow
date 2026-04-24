// Pinia + vue-query facade for goals (plan-008 Phase 5 Sprint 6).

import { defineStore } from 'pinia'
import { useMutation, useQuery, useQueryClient } from '@tanstack/vue-query'

import endpoints from '../api/endpoints'
import type { CreateGoalInput, Goal, UpdateGoalInput } from '../api/types'

export const GOALS_QUERY_KEY = ['goals'] as const

export const useGoalsStore = defineStore('goals', () => {
  const queryClient = useQueryClient()

  function useGoalsQuery() {
    return useQuery<Goal[]>({
      queryKey: GOALS_QUERY_KEY,
      queryFn: () => endpoints.goals.list(),
    })
  }

  function invalidateAll(): Promise<void> {
    return queryClient.invalidateQueries({ queryKey: GOALS_QUERY_KEY }).then(() => undefined)
  }

  const createMutation = useMutation({
    mutationFn: (input: CreateGoalInput) => endpoints.goals.create(input),
    onSuccess: () => invalidateAll(),
  })

  const updateMutation = useMutation({
    mutationFn: (input: { goalId: string } & UpdateGoalInput) => endpoints.goals.update(input),
    onSuccess: () => invalidateAll(),
  })

  const deleteMutation = useMutation({
    mutationFn: (goalId: string) => endpoints.goals.delete({ goalId }),
    onSuccess: () => invalidateAll(),
  })

  return {
    useGoalsQuery,
    invalidateAll,
    create: createMutation,
    update: updateMutation,
    delete: deleteMutation,
  }
})
