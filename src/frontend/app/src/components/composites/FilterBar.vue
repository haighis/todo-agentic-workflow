<!--
  FilterBar — status, sort, search for list/inbox views (plan-008 T36).
  Reads/writes `useListFiltersStore`.
-->
<script setup lang="ts">
import { storeToRefs } from 'pinia'

import { useListFiltersStore } from '../../stores/listFilters'
import type { TodoSortByField, TodoSortDir } from '../../api/types'

const store = useListFiltersStore()
const { status, sortBy, sortDir, search } = storeToRefs(store)

const statusOptions: Array<{ value: 'Active' | 'Completed' | 'All'; label: string }> = [
  { value: 'Active', label: 'Active' },
  { value: 'Completed', label: 'Completed' },
  { value: 'All', label: 'All' },
]

const sortOptions: Array<{ value: TodoSortByField; label: string }> = [
  { value: 'CreatedAt', label: 'Created' },
  { value: 'DueDate', label: 'Due date' },
  { value: 'Priority', label: 'Priority' },
  { value: 'Title', label: 'Title' },
]

const dirOptions: Array<{ value: TodoSortDir; label: string }> = [
  { value: 'Asc', label: 'Ascending' },
  { value: 'Desc', label: 'Descending' },
]
</script>

<template>
  <div class="filter-bar" role="search" aria-label="Filter and sort todos">
    <label class="filter-field">
      <span class="filter-label">Status</span>
      <select v-model="status" class="filter-select">
        <option v-for="o in statusOptions" :key="o.value" :value="o.value">{{ o.label }}</option>
      </select>
    </label>
    <label class="filter-field">
      <span class="filter-label">Sort by</span>
      <select v-model="sortBy" class="filter-select">
        <option v-for="o in sortOptions" :key="o.value" :value="o.value">{{ o.label }}</option>
      </select>
    </label>
    <label class="filter-field">
      <span class="filter-label">Direction</span>
      <select v-model="sortDir" class="filter-select">
        <option v-for="o in dirOptions" :key="o.value" :value="o.value">{{ o.label }}</option>
      </select>
    </label>
    <label class="filter-field filter-grow">
      <span class="filter-label">Search</span>
      <input
        v-model="search"
        type="search"
        class="filter-search"
        placeholder="Search titles…"
        autocomplete="off"
      />
    </label>
  </div>
</template>

<style scoped>
.filter-bar {
  display: flex;
  flex-wrap: wrap;
  gap: 10px 12px;
  align-items: flex-end;
  padding: 12px 2px 14px;
}

.filter-field {
  display: flex;
  flex-direction: column;
  gap: 4px;
  min-width: 0;
}

.filter-grow {
  flex: 1 1 180px;
}

.filter-label {
  font-family: var(--font-body);
  font-size: 11px;
  font-weight: 600;
  text-transform: uppercase;
  letter-spacing: 0.04em;
  color: var(--clay-500);
}

.filter-select,
.filter-search {
  font-family: var(--font-body);
  font-size: 14px;
  padding: 8px 10px;
  border-radius: 10px;
  border: 1px solid var(--stone);
  background: var(--linen);
  color: var(--ink);
  min-width: 0;
}

.filter-search {
  width: 100%;
}

</style>
