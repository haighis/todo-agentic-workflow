// Pinia store wrapping vue-query for the Today snapshot (plan-008 Phase 2).

import { defineStore } from 'pinia'
import { useQuery, useQueryClient } from '@tanstack/vue-query'

import endpoints from '../api/endpoints'
import type { TodaySnapshot } from '../api/types'

export const TODAY_QUERY_KEY = ['today'] as const

export const useTodayStore = defineStore('today', () => {
  const queryClient = useQueryClient()

  function useTodayQuery() {
    return useQuery<TodaySnapshot>({
      queryKey: TODAY_QUERY_KEY,
      queryFn: () => endpoints.today.get(),
    })
  }

  function invalidate(): Promise<void> {
    return queryClient.invalidateQueries({ queryKey: TODAY_QUERY_KEY }).then(() => undefined)
  }

  return {
    useTodayQuery,
    invalidate,
  }
})
