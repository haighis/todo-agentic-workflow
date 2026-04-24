<!--
  TodoItemMenu — small triangle/chevron menu trigger that opens a
  dropdown with Edit / Complete / Defer / Delete actions.

  Pure presentational: emits one of `edit`, `complete`, `defer`,
  `delete` when the corresponding item is chosen. Closes the menu on
  outside click or Escape; the parent owns the wrapping todo state.
-->
<script setup lang="ts">
import './TodoItemMenu.css'
import { onBeforeUnmount, ref } from 'vue'
import IconChevron from '../icons/IconChevron.vue'

const emit = defineEmits<{
  edit: []
  complete: []
  defer: []
  delete: []
}>()

const open = ref(false)
const rootRef = ref<HTMLElement | null>(null)

function toggle() {
  open.value = !open.value
}

function close() {
  open.value = false
}

function onAction(action: 'edit' | 'complete' | 'defer' | 'delete') {
  switch (action) {
    case 'edit':
      emit('edit')
      break
    case 'complete':
      emit('complete')
      break
    case 'defer':
      emit('defer')
      break
    case 'delete':
      emit('delete')
      break
  }
  close()
}

function onDocClick(ev: MouseEvent) {
  if (!open.value) return
  const root = rootRef.value
  if (root && ev.target instanceof Node && !root.contains(ev.target)) {
    close()
  }
}

function onKey(ev: KeyboardEvent) {
  if (ev.key === 'Escape' && open.value) close()
}

if (typeof window !== 'undefined') {
  window.addEventListener('click', onDocClick)
  window.addEventListener('keydown', onKey)
}

onBeforeUnmount(() => {
  if (typeof window !== 'undefined') {
    window.removeEventListener('click', onDocClick)
    window.removeEventListener('keydown', onKey)
  }
})
</script>

<template>
  <div ref="rootRef" class="todo-item-menu">
    <button
      type="button"
      class="todo-item-menu-trigger"
      :aria-expanded="open ? 'true' : 'false'"
      aria-haspopup="menu"
      aria-label="Task actions"
      @click.stop="toggle"
    >
      <IconChevron :size="14" />
    </button>
    <div v-if="open" class="todo-item-menu-pop" role="menu">
      <button type="button" role="menuitem" class="todo-item-menu-item" @click.stop="onAction('edit')">
        Edit
      </button>
      <button
        type="button"
        role="menuitem"
        class="todo-item-menu-item"
        @click.stop="onAction('complete')"
      >
        Complete
      </button>
      <button
        type="button"
        role="menuitem"
        class="todo-item-menu-item"
        @click.stop="onAction('defer')"
      >
        Defer
      </button>
      <button
        type="button"
        role="menuitem"
        class="todo-item-menu-item todo-item-menu-item--danger"
        @click.stop="onAction('delete')"
      >
        Delete
      </button>
    </div>
  </div>
</template>
