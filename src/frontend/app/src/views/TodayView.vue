<!--
  TodayView — home screen for the authenticated user (plan-008 Phase 5).
  Wires `useTodayStore` into ListSection + TaskRow composites and adds the
  suggestion-chip affordance that seeds a new chat turn via useChatStream.
-->
<script setup lang="ts">
import { computed } from 'vue'
import { useMutation, useQueryClient } from '@tanstack/vue-query'

import ListSection from '../components/composites/ListSection.vue'
import TaskRow from '../components/composites/TaskRow.vue'
import DueDateChip from '../components/primitives/DueDateChip.vue'
import DeferralHint from '../components/primitives/DeferralHint.vue'
import SuggestChip from '../components/primitives/SuggestChip.vue'
import Pill from '../components/primitives/Pill.vue'
import Button from '../components/primitives/Button.vue'
import Skeleton from '../components/primitives/Skeleton.vue'

import { useTodayStore } from '../stores/today'
import { useTodosStore } from '../stores/todos'
import endpoints from '../api/endpoints'
import type { Conversation, Todo } from '../api/types'
import { useChatStream } from '../composables/useChatStream'
import { useToast } from '../composables/useToast'

const today = useTodayStore()
const todos = useTodosStore()
const query = today.useTodayQuery()
const queryClient = useQueryClient()
const stream = useChatStream()
const toast = useToast()

const overdue = computed<Todo[]>(() => query.data.value?.overdue ?? [])
const dueToday = computed<Todo[]>(() => query.data.value?.dueToday ?? [])
const suggestions = computed<string[]>(() => query.data.value?.suggestions ?? [])
const hasAny = computed(() => overdue.value.length > 0 || dueToday.value.length > 0)

const createConversation = useMutation({
  mutationFn: () => endpoints.conversations.create({ type: 'Chat' }),
})

async function onSuggestionPick(text: string): Promise<void> {
  try {
    // Reuse any existing conversation in the active cache; otherwise open a
    // new one. The ChatDock/ChatSurface keeps its own activeId, but the view
    // shouldn't couple to it — a fresh conversation is always a valid target.
    const existing = queryClient
      .getQueryCache()
      .findAll({ queryKey: ['conversations'] })
      .map((q) => q.state.data as Conversation | undefined)
      .find((c) => c && typeof c === 'object' && 'id' in (c as Conversation))
    const convoId = existing?.id ?? (await createConversation.mutateAsync()).id
    await stream.send(convoId, text)
  } catch {
    toast.show({ message: "Couldn't open chat.", variant: 'danger' })
  }
}

function onComplete(todoId: string): void {
  todos.complete.mutate(todoId)
}
</script>

<template>
  <main class="list-view today-view">
    <h1 class="visually-hidden">Today</h1>
    <div v-if="query.isPending.value" class="today-loading">
      <Skeleton width="40%" />
      <Skeleton width="72%" />
      <Skeleton width="58%" />
    </div>

    <div v-else-if="query.isError.value" class="today-error">
      <Pill variant="danger">{{ query.error.value?.message ?? "Couldn't load today." }}</Pill>
      <Button variant="primary" @click="() => today.invalidate()">Retry</Button>
    </div>

    <template v-else>
      <div v-if="suggestions.length > 0" class="today-suggestions">
        <SuggestChip
          v-for="(text, i) in suggestions"
          :key="i"
          @click="() => onSuggestionPick(text)"
        >
          {{ text }}
        </SuggestChip>
      </div>

      <ListSection
        v-if="overdue.length > 0"
        title="Overdue"
        :count="overdue.length"
      >
        <TaskRow
          v-for="t in overdue"
          :key="t.id"
          :done="t.isCompleted"
          @toggle="() => onComplete(t.id)"
        >
          <template #title>{{ t.title }}</template>
          <template #meta>
            <DueDateChip :due-date="t.dueDate" :overdue="true" />
            <DeferralHint :deferral-count="t.deferralCount" />
          </template>
        </TaskRow>
      </ListSection>

      <ListSection title="Today" :count="dueToday.length">
        <TaskRow
          v-for="t in dueToday"
          :key="t.id"
          :done="t.isCompleted"
          @toggle="() => onComplete(t.id)"
        >
          <template #title>{{ t.title }}</template>
          <template #meta>
            <DueDateChip :due-date="t.dueDate" />
            <DeferralHint :deferral-count="t.deferralCount" />
          </template>
        </TaskRow>
      </ListSection>

      <p v-if="!hasAny" class="today-empty">Nothing due today — a quiet one.</p>
    </template>
  </main>
</template>

<style scoped>
.today-view {
  max-width: 720px;
  margin: 0 auto;
}

.today-loading,
.today-error {
  padding: 24px 20px;
  display: flex;
  flex-direction: column;
  gap: 14px;
  align-items: flex-start;
}

.today-suggestions {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  padding: 0 2px;
}

.today-empty {
  font-family: var(--font-display);
  font-style: italic;
  font-size: 18px;
  color: var(--clay-500);
  padding: 24px 2px;
}
</style>
