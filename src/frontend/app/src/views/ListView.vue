<!--
  ListView — /lists/:listId and /lists/:listId/todos/:todoId (plan-008 T36–T37).
  Inbox uses listId sentinel `inbox`. FilterBar + detail panel + delete confirm.
-->
<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { storeToRefs } from 'pinia'
import { useMediaQuery } from '@vueuse/core'

import TaskRow from '../components/composites/TaskRow.vue'
import TodoItemMenu from '../components/primitives/TodoItemMenu.vue'
import DueDateChip from '../components/primitives/DueDateChip.vue'
import DeferralHint from '../components/primitives/DeferralHint.vue'
import Pill from '../components/primitives/Pill.vue'
import Button from '../components/primitives/Button.vue'
import Skeleton from '../components/primitives/Skeleton.vue'
import FilterBar from '../components/composites/FilterBar.vue'
import TodoDetailPanel from '../components/composites/TodoDetailPanel.vue'
import ConfirmDialog from '../components/composites/ConfirmDialog.vue'
import ListSection from '../components/composites/ListSection.vue'

import { useTodosStore } from '../stores/todos'
import { useListFiltersStore } from '../stores/listFilters'

import { FIELD_MAX_LENGTH } from '../config/fieldMaxLengths'
import endpoints from '../api/endpoints'
import type { Todo, TodoFilters } from '../api/types'
import { useQuery } from '@tanstack/vue-query'

const route = useRoute()
const router = useRouter()
const isDesktop = useMediaQuery('(min-width: 900px)')

const todos = useTodosStore()
const listFilters = useListFiltersStore()
const { status } = storeToRefs(listFilters)

const listSlug = computed(() =>
  typeof route.params.listId === 'string' ? route.params.listId : String(route.params.listId ?? ''),
)
const isInbox = computed(() => listSlug.value === 'inbox')

const todoId = computed<string | undefined>(() =>
  typeof route.params.todoId === 'string' ? route.params.todoId : undefined,
)

const apiFilters = computed<TodoFilters>(() => ({
  ...(isInbox.value ? { unlistedOnly: true as const } : { listId: listSlug.value }),
  status: listFilters.status,
  sortBy: listFilters.sortBy,
  sortDir: listFilters.sortDir,
  search: listFilters.search.trim() || undefined,
}))

const todosQuery = todos.useTodosQuery(apiFilters)

const listQuery = useQuery({
  queryKey: computed(() => ['lists', listSlug.value]),
  queryFn: async () =>
    listSlug.value && !isInbox.value ? endpoints.lists.get({ listId: listSlug.value }) : null,
  enabled: computed(() => !!listSlug.value && !isInbox.value),
})

const heading = computed(() => {
  if (isInbox.value) return 'Inbox'
  return listQuery.data.value?.name ?? 'List'
})

/** Partition rows for Active+Completed UX when showing `All`; otherwise rely on API slice. */
const rows = computed<Todo[]>(() => todosQuery.data.value ?? [])

const active = computed<Todo[]>(() => {
  if (status.value !== 'All') return rows.value
  return rows.value.filter((t) => !t.isCompleted)
})

const completed = computed<Todo[]>(() => {
  if (status.value !== 'All') return []
  return rows.value.filter((t) => t.isCompleted)
})

const draft = ref('')
const completedOpen = ref(false)

const pendingDeleteId = ref<string | null>(null)

function onAdd(ev?: Event): void {
  if (ev) ev.preventDefault()
  const title = draft.value.trim()
  if (!title) return
  todos.create.mutate({
    title,
    listId: isInbox.value ? null : listSlug.value,
  })
  draft.value = ''
}

function onComplete(id: string): void {
  todos.complete.mutate(id)
}

function onDefer(id: string): void {
  const tomorrow = new Date(Date.now() + 24 * 60 * 60 * 1000).toISOString()
  todos.defer.mutate({ todoId: id, until: tomorrow })
}

function askDelete(id: string): void {
  pendingDeleteId.value = id
}

function confirmDelete(): void {
  const id = pendingDeleteId.value
  if (!id) return
  todos.delete.mutate(id)
  if (todoId.value === id) closeDetail()
  pendingDeleteId.value = null
}

function cancelDelete(): void {
  pendingDeleteId.value = null
}

function openTodo(id: string): void {
  void router.push({
    name: 'list-todo',
    params: { listId: listSlug.value, todoId: id },
  })
}

function closeDetail(): void {
  void router.push({
    name: 'list',
    params: { listId: listSlug.value },
  })
}

function onRowClick(id: string, ev: MouseEvent): void {
  const el = ev.target
  if (!(el instanceof Element)) return
  if (el.closest('.todo-item-menu')) return
  if (el.closest('.task-inline-check')) return
  openTodo(id)
}

function onRowKey(id: string, ev: KeyboardEvent): void {
  if (ev.key !== 'Enter' && ev.key !== ' ') return
  ev.preventDefault()
  openTodo(id)
}
</script>

<template>
  <main id="main" class="list-view list-view-page" :class="{ 'list-view--split': todoId && isDesktop }">
    <div class="list-view-columns">
      <div class="list-view-main-col">
        <header class="list-view-header">
          <h1 class="list-view-title">{{ heading }}</h1>
          <span class="list-view-count">{{ active.length }} active</span>
        </header>

        <FilterBar />

        <form class="list-view-composer" @submit="onAdd">
          <input
            v-model="draft"
            class="list-view-composer-input"
            type="text"
            placeholder="Add a todo…"
            aria-label="Add a new todo to this list"
            :maxlength="FIELD_MAX_LENGTH.todoTitle"
          />
          <Button type="submit" variant="primary" :disabled="!draft.trim()">Add</Button>
        </form>

        <div v-if="todosQuery.isPending.value" class="list-view-loading">
          <Skeleton width="62%" />
          <Skeleton width="82%" />
          <Skeleton width="48%" />
        </div>

        <div v-else-if="todosQuery.isError.value" class="list-view-error">
          <Pill variant="danger">{{ todosQuery.error.value?.message ?? "Couldn't load list." }}</Pill>
          <Button variant="primary" @click="() => todos.invalidateAll()">Retry</Button>
        </div>

        <template v-else>
          <ListSection v-if="status !== 'Completed' && active.length > 0" title="Active" :count="active.length">
            <div
              v-for="t in active"
              :key="t.id"
              class="list-view-row"
              role="button"
              tabindex="0"
              :aria-current="todoId === t.id ? 'true' : undefined"
              @click="onRowClick(t.id, $event)"
              @keydown="onRowKey(t.id, $event)"
            >
              <TaskRow :done="t.isCompleted" @toggle.stop="() => onComplete(t.id)">
                <template #title>{{ t.title }}</template>
                <template #meta>
                  <DueDateChip v-if="t.dueDate" :due-date="t.dueDate" />
                  <DeferralHint :deferral-count="t.deferralCount" />
                </template>
              </TaskRow>
              <TodoItemMenu
                @click.stop
                @edit="() => openTodo(t.id)"
                @complete="() => onComplete(t.id)"
                @defer="() => onDefer(t.id)"
                @delete="() => askDelete(t.id)"
              />
            </div>
          </ListSection>

          <ListSection
            v-else-if="status === 'Completed' && rows.length > 0"
            title="Completed"
            :count="rows.length"
          >
            <div
              v-for="t in rows"
              :key="t.id"
              class="list-view-row"
              role="button"
              tabindex="0"
              :aria-current="todoId === t.id ? 'true' : undefined"
              @click="onRowClick(t.id, $event)"
              @keydown="onRowKey(t.id, $event)"
            >
              <TaskRow :done="t.isCompleted" @toggle.stop="() => onComplete(t.id)">
                <template #title>{{ t.title }}</template>
              </TaskRow>
              <TodoItemMenu
                @click.stop
                @edit="() => openTodo(t.id)"
                @complete="() => onComplete(t.id)"
                @defer="() => onDefer(t.id)"
                @delete="() => askDelete(t.id)"
              />
            </div>
          </ListSection>

          <p v-else-if="status === 'Completed' && rows.length === 0" class="list-view-empty">
            No completed todos match your filters.
          </p>

          <p v-else-if="status !== 'Completed' && active.length === 0 && completed.length === 0" class="list-view-empty">
            {{ isInbox ? 'Inbox is empty — capture something from chat or add above.' : 'This list is empty. Add your first todo above.' }}
          </p>

          <section v-if="status === 'All' && completed.length > 0" class="list-view-completed">
            <button
              type="button"
              class="list-view-collapse"
              :aria-expanded="completedOpen ? 'true' : 'false'"
              @click="() => (completedOpen = !completedOpen)"
            >
              <span>{{ completedOpen ? '▾' : '▸' }}</span>
              Completed ({{ completed.length }})
            </button>
            <ListSection v-if="completedOpen" title="Completed" :count="completed.length">
              <div
                v-for="t in completed"
                :key="t.id"
                class="list-view-row"
                role="button"
                tabindex="0"
                :aria-current="todoId === t.id ? 'true' : undefined"
                @click="onRowClick(t.id, $event)"
                @keydown="onRowKey(t.id, $event)"
              >
                <TaskRow :done="t.isCompleted" @toggle.stop="() => onComplete(t.id)">
                  <template #title>{{ t.title }}</template>
                </TaskRow>
                <TodoItemMenu
                  @click.stop
                  @edit="() => openTodo(t.id)"
                  @complete="() => onComplete(t.id)"
                  @defer="() => onDefer(t.id)"
                  @delete="() => askDelete(t.id)"
                />
              </div>
            </ListSection>
          </section>
        </template>
      </div>

      <div v-if="todoId && isDesktop" class="list-view-detail-col">
        <TodoDetailPanel :todo-id="todoId" @close="closeDetail" @delete="askDelete" />
      </div>
    </div>

    <Teleport v-if="todoId && !isDesktop" to="body">
      <div class="todo-mobile-overlay" @click.self="closeDetail">
        <TodoDetailPanel :todo-id="todoId" @close="closeDetail" @delete="askDelete" />
      </div>
    </Teleport>

    <ConfirmDialog
      :open="pendingDeleteId !== null"
      title="Delete this todo?"
      message="This cannot be undone."
      confirm-label="Delete"
      dangerous
      @confirm="confirmDelete"
      @cancel="cancelDelete"
    />
  </main>
</template>

<style scoped>
.list-view-page {
  max-width: 960px;
  margin: 0 auto;
}

.list-view-page.list-view--split {
  max-width: none;
}

.list-view-columns {
  display: flex;
  align-items: stretch;
  gap: 24px;
  min-height: min(70vh, 900px);
}

.list-view-main-col {
  flex: 1 1 auto;
  min-width: 0;
}

.list-view--split .list-view-main-col {
  max-width: 720px;
  padding-right: 20px;
}

.list-view-detail-col {
  flex: 0 0 min(380px, 38vw);
  position: sticky;
  top: 0;
  align-self: flex-start;
  max-height: 100vh;
  overflow: auto;
  padding-right: 20px;
}

.list-view-header {
  display: flex;
  align-items: baseline;
  gap: 12px;
  padding: 0 2px;
  margin-bottom: 12px;
}

.list-view-title {
  font-family: var(--font-display);
  font-size: 28px;
  font-weight: 500;
  letter-spacing: -0.02em;
  color: var(--ink-deep);
  margin: 0;
}

.list-view-count {
  font-family: var(--font-display);
  font-style: italic;
  font-size: 14px;
  color: var(--clay-500);
}

.list-view-composer {
  display: flex;
  gap: 8px;
  padding: 0 2px;
}

.list-view-composer-input {
  flex: 1;
  font-family: var(--font-body);
  font-size: 14px;
  padding: 10px 14px;
  border-radius: 10px;
  border: 1px solid var(--stone);
  background: var(--linen);
  color: var(--ink);
}

.list-view-composer-input:focus-visible {
  outline: none;
  border-color: var(--violet-600);
  box-shadow: var(--shadow-violet);
}

.list-view-loading,
.list-view-error {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 4px 2px;
  align-items: flex-start;
}

.list-view-row {
  display: flex;
  align-items: flex-start;
  gap: 4px;
  cursor: pointer;
  border-radius: 10px;
  padding: 4px 2px;
}

.list-view-row:focus-visible {
  outline: none;
  box-shadow: var(--shadow-violet);
}

.list-view-row > :deep(.task-row) {
  flex: 1;
  min-width: 0;
}

.list-view-empty {
  font-family: var(--font-display);
  font-style: italic;
  color: var(--clay-500);
  padding: 20px 2px;
}

.list-view-collapse {
  appearance: none;
  background: transparent;
  border: 0;
  color: var(--clay-500);
  font-family: var(--font-body);
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  padding: 8px 2px;
  display: inline-flex;
  gap: 6px;
  align-items: center;
}

.todo-mobile-overlay {
  position: fixed;
  inset: 0;
  z-index: 1100;
  background: rgba(24, 18, 35, 0.45);
  display: flex;
  justify-content: flex-end;
  align-items: stretch;
}

.todo-mobile-overlay :deep(.todo-detail) {
  width: min(100%, 440px);
  min-height: 100%;
  border-left: 1px solid var(--stone);
  box-shadow: -12px 0 28px rgba(24, 18, 35, 0.12);
}
</style>
