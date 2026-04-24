// Pinia store for list / inbox browsing filters (plan-008 Phase 5 T36).
// Bound to FilterBar; vue-query keys include these fields via ListView.

import { ref } from 'vue'
import { defineStore } from 'pinia'

import type { TodoSortByField, TodoSortDir } from '../api/types'

export const useListFiltersStore = defineStore('listFilters', () => {
  const status = ref<'Active' | 'Completed' | 'All'>('All')
  const sortBy = ref<TodoSortByField>('CreatedAt')
  const sortDir = ref<TodoSortDir>('Desc')
  const search = ref('')

  function reset(): void {
    status.value = 'All'
    sortBy.value = 'CreatedAt'
    sortDir.value = 'Desc'
    search.value = ''
  }

  return { status, sortBy, sortDir, search, reset }
})
