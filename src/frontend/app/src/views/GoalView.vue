<!--
  GoalView — /goals/:goalId (plan-008 Phase 5). Shows goal metadata, todos
  scoped to the goal, and decomposition (backend stub records timestamp).
-->
<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/vue-query'

import ListSection from '../components/composites/ListSection.vue'
import TaskRow from '../components/composites/TaskRow.vue'
import TodoItemMenu from '../components/primitives/TodoItemMenu.vue'
import DueDateChip from '../components/primitives/DueDateChip.vue'
import DeferralHint from '../components/primitives/DeferralHint.vue'
import Pill from '../components/primitives/Pill.vue'
import Button from '../components/primitives/Button.vue'
import Skeleton from '../components/primitives/Skeleton.vue'

import { useTodosStore } from '../stores/todos'
import endpoints from '../api/endpoints'
import type { Goal, Todo, TodoFilters } from '../api/types'
import { useToast } from '../composables/useToast'

const route = useRoute()
const goalId = computed<string>(() =>
  typeof route.params.goalId === 'string' ? route.params.goalId : String(route.params.goalId ?? ''),
)

const queryClient = useQueryClient()
const todos = useTodosStore()
const toast = useToast()

const goalQuery = useQuery<Goal>({
  queryKey: computed(() => ['goals', 'detail', goalId.value]),
  queryFn: () => endpoints.goals.get({ goalId: goalId.value }),
  enabled: computed(() => !!goalId.value),
})

const filters = computed<TodoFilters | undefined>(() =>
  goalId.value ? { goalId: goalId.value, status: 'All' } : undefined,
)
const todosQuery = todos.useTodosQuery(filters)

const active = computed<Todo[]>(() =>
  (todosQuery.data.value ?? []).filter((t) => !t.isCompleted),
)
const completed = computed<Todo[]>(() =>
  (todosQuery.data.value ?? []).filter((t) => t.isCompleted),
)

const decompose = useMutation({
  mutationFn: () => endpoints.goals.decompose({ goalId: goalId.value }),
  onSuccess: async () => {
    await Promise.all([
      todos.invalidateAll(),
      queryClient.invalidateQueries({ queryKey: ['goals', 'detail', goalId.value] }),
      queryClient.invalidateQueries({ queryKey: ['goals'] }),
    ])
    toast.show({ message: 'Goal updated.', variant: 'success' })
  },
  onError: (err: Error) =>
    toast.show({ message: err.message || 'Decomposition failed.', variant: 'danger' }),
})

function onComplete(id: string): void {
  todos.complete.mutate(id)
}

function onDefer(id: string): void {
  const tomorrow = new Date(Date.now() + 24 * 60 * 60 * 1000).toISOString()
  todos.defer.mutate({ todoId: id, until: tomorrow })
}

function onDelete(id: string): void {
  todos.delete.mutate(id)
}
</script>

<template>
  <main id="main" class="goal-view">
    <div v-if="goalQuery.isPending.value" class="goal-loading">
      <Skeleton width="52%" />
      <Skeleton width="72%" />
    </div>

    <div v-else-if="goalQuery.isError.value" class="goal-error">
      <Pill variant="danger">{{ goalQuery.error.value?.message ?? "Couldn't load goal." }}</Pill>
      <Button variant="primary" @click="() => queryClient.invalidateQueries({ queryKey: ['goals', 'detail', goalId] })">
        Retry
      </Button>
    </div>

    <template v-else-if="goalQuery.data.value">
      <header class="goal-header">
        <h1 class="goal-title">{{ goalQuery.data.value.title }}</h1>
        <p v-if="goalQuery.data.value.description" class="goal-desc">
          {{ goalQuery.data.value.description }}
        </p>
        <div class="goal-actions">
          <Button
            variant="primary"
            :disabled="decompose.isPending.value"
            @click="() => decompose.mutate()"
          >
            {{ decompose.isPending.value ? 'Working…' : 'Break into todos' }}
          </Button>
        </div>
      </header>

      <div v-if="todosQuery.isPending.value" class="goal-loading">
        <Skeleton width="62%" />
        <Skeleton width="48%" />
      </div>

      <div v-else-if="todosQuery.isError.value" class="goal-error">
        <Pill variant="danger">{{ todosQuery.error.value?.message ?? "Couldn't load todos." }}</Pill>
        <Button variant="primary" @click="() => todos.invalidateAll()">Retry</Button>
      </div>

      <template v-else>
        <ListSection v-if="active.length > 0" title="Active" :count="active.length">
          <div v-for="t in active" :key="t.id" class="goal-row">
            <TaskRow :done="t.isCompleted" @toggle="() => onComplete(t.id)">
              <template #title>{{ t.title }}</template>
              <template #meta>
                <DueDateChip v-if="t.dueDate" :due-date="t.dueDate" />
                <DeferralHint :deferral-count="t.deferralCount" />
              </template>
            </TaskRow>
            <TodoItemMenu
              @complete="() => onComplete(t.id)"
              @defer="() => onDefer(t.id)"
              @delete="() => onDelete(t.id)"
            />
          </div>
        </ListSection>

        <ListSection v-if="completed.length > 0" title="Completed" :count="completed.length">
          <div v-for="t in completed" :key="t.id" class="goal-row">
            <TaskRow :done="t.isCompleted" @toggle="() => onComplete(t.id)">
              <template #title>{{ t.title }}</template>
            </TaskRow>
            <TodoItemMenu
              @complete="() => onComplete(t.id)"
              @defer="() => onDefer(t.id)"
              @delete="() => onDelete(t.id)"
            />
          </div>
        </ListSection>

        <p v-if="active.length === 0 && completed.length === 0" class="goal-empty">
          No todos for this goal yet. Use “Break into todos” when the agent is connected, or add tasks from chat.
        </p>
      </template>
    </template>
  </main>
</template>

<style scoped>
.goal-view {
  max-width: 720px;
  margin: 0 auto;
}

.goal-header {
  padding: 0 2px 16px;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.goal-title {
  font-family: var(--font-display);
  font-size: 28px;
  font-weight: 500;
  letter-spacing: -0.02em;
  color: var(--ink-deep);
  margin: 0;
}

.goal-desc {
  font-family: var(--font-body);
  color: var(--clay-500);
  margin: 0;
  max-width: 56ch;
}

.goal-actions {
  display: flex;
  gap: 8px;
}

.goal-loading,
.goal-error {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 8px 2px;
  align-items: flex-start;
}

.goal-row {
  display: flex;
  align-items: flex-start;
  gap: 4px;
}

.goal-row > :first-child {
  flex: 1;
  min-width: 0;
}

.goal-empty {
  font-family: var(--font-display);
  font-style: italic;
  color: var(--clay-500);
  padding: 20px 2px;
}
</style>
