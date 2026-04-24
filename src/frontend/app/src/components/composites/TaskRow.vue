<!--
  Port of .task-row from src/frontend/styles/app.css:574–590.
  Reuses the .task-inline-check glyph (T23) so the inline-task and
  list-row states are visually identical.
-->
<script setup lang="ts">
defineProps<{
  done?: boolean
}>()

defineEmits<{
  toggle: []
}>()
</script>

<template>
  <div class="task-row">
    <button
      type="button"
      :class="['task-inline-check', done ? 'done' : null]"
      :aria-pressed="done ? 'true' : 'false'"
      aria-label="Complete task"
      @click="$emit('toggle')"
    >
      <svg
        v-if="done"
        aria-hidden="true"
        focusable="false"
        width="12"
        height="12"
        viewBox="0 0 12 12"
      >
        <path
          d="M2.5 6.5 5 9l4.5-5.5"
          fill="none"
          stroke="currentColor"
          stroke-width="1.8"
          stroke-linecap="round"
          stroke-linejoin="round"
        />
      </svg>
    </button>
    <div class="task-row-body">
      <div :class="['task-row-title', done ? 'done' : null]">
        <slot name="title" />
      </div>
      <div v-if="$slots.meta" class="task-row-meta">
        <slot name="meta" />
      </div>
    </div>
  </div>
</template>
