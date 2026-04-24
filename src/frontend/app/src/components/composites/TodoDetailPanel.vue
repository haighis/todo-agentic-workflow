<!--
  Todo detail — desktop aside / mobile full-width panel (plan-008 T37).
  Loads one todo by id; title/description edits use optimistic PATCH.
-->
<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useQuery } from '@tanstack/vue-query'

import Button from '../primitives/Button.vue'
import { FIELD_MAX_LENGTH } from '../../config/fieldMaxLengths'
import endpoints from '../../api/endpoints'
import type { Todo } from '../../api/types'
import { useTodosStore } from '../../stores/todos'

const props = defineProps<{
  todoId: string | undefined
}>()

const emit = defineEmits<{
  close: []
  delete: [id: string]
}>()

const todos = useTodosStore()

const q = useQuery<Todo>({
  queryKey: computed(() => ['todo', props.todoId ?? '']),
  queryFn: () => endpoints.todos.get({ todoId: props.todoId! }),
  enabled: computed(() => !!props.todoId),
})

const titleDraft = ref('')
const descriptionDraft = ref('')

watch(
  () => q.data.value,
  (t) => {
    if (!t) return
    titleDraft.value = t.title
    descriptionDraft.value = t.description ?? ''
  },
  { immediate: true },
)

function onSaveTitle(): void {
  if (!props.todoId || !q.data.value) return
  const next = titleDraft.value.trim()
  if (!next || next === q.data.value.title) return
  todos.update.mutate({ todoId: props.todoId, title: next })
}

function onSaveDescription(): void {
  if (!props.todoId || !q.data.value) return
  const next = descriptionDraft.value.trim()
  const normalized = next.length ? next : null
  if (normalized === (q.data.value.description ?? null)) return
  todos.update.mutate({ todoId: props.todoId, description: normalized })
}
</script>

<template>
  <aside v-if="todoId" class="todo-detail" aria-label="Todo details">
    <div class="todo-detail-head">
      <h2 class="todo-detail-heading">Details</h2>
      <button type="button" class="todo-detail-close" aria-label="Close panel" @click="emit('close')">
        ×
      </button>
    </div>

    <div v-if="q.isPending.value" class="todo-detail-body muted">Loading…</div>
    <div v-else-if="q.isError.value" class="todo-detail-body danger">
      {{ q.error.value?.message ?? 'Could not load todo.' }}
    </div>
    <div v-else-if="q.data.value" class="todo-detail-body">
      <label class="field">
        <span class="field-label">Title</span>
        <input
          v-model="titleDraft"
          class="field-input"
          type="text"
          :maxlength="FIELD_MAX_LENGTH.todoTitle"
          @blur="onSaveTitle"
          @keydown.enter.prevent="onSaveTitle"
        />
      </label>
      <label class="field">
        <span class="field-label">Notes</span>
        <textarea
          v-model="descriptionDraft"
          class="field-textarea"
          rows="5"
          :maxlength="FIELD_MAX_LENGTH.todoDescription"
          @blur="onSaveDescription"
        />
      </label>
      <div class="danger-zone">
        <Button variant="ghost" class="delete-btn" @click="emit('delete', todoId)">Delete todo…</Button>
      </div>
    </div>
  </aside>
</template>

<style scoped>
.todo-detail {
  display: flex;
  flex-direction: column;
  border-left: 1px solid var(--stone);
  background: var(--card-bg, var(--linen));
  min-height: 100%;
}

.todo-detail-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 14px 16px 10px;
  border-bottom: 1px solid var(--stone);
}

.todo-detail-heading {
  margin: 0;
  font-family: var(--font-display);
  font-size: 16px;
  font-weight: 600;
  color: var(--ink-deep);
}

.todo-detail-close {
  appearance: none;
  border: 0;
  background: transparent;
  font-size: 24px;
  line-height: 1;
  cursor: pointer;
  color: var(--clay-500);
  padding: 4px 8px;
  border-radius: 8px;
}

.todo-detail-body {
  padding: 16px;
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.muted {
  color: var(--clay-500);
  font-family: var(--font-body);
  font-size: 14px;
}

.danger {
  color: #b91c1c;
  font-size: 14px;
}

.field {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.field-label {
  font-size: 11px;
  font-weight: 600;
  text-transform: uppercase;
  letter-spacing: 0.04em;
  color: var(--clay-500);
}

.field-input,
.field-textarea {
  font-family: var(--font-body);
  font-size: 14px;
  padding: 10px 12px;
  border-radius: 10px;
  border: 1px solid var(--stone);
  background: var(--linen);
  color: var(--ink);
  width: 100%;
  box-sizing: border-box;
}

.field-textarea {
  resize: vertical;
  min-height: 96px;
}

.danger-zone {
  margin-top: 8px;
  padding-top: 12px;
  border-top: 1px dashed var(--stone);
}

.delete-btn {
  color: #b91c1c !important;
}
</style>
