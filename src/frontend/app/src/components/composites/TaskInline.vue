<!--
  Port of .task-inline from src/frontend/styles/app.css:364–409.
  The done state uses color + a filled-disc + check-glyph pair so
  we satisfy ADR-004 §5 "Typography is never the only signal".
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
  <div class="task-inline">
    <div class="task-inline-top">
      <button
        type="button"
        :class="['task-inline-check', done ? 'done' : null]"
        :aria-pressed="done ? 'true' : 'false'"
        aria-label="Complete task"
        @click="$emit('toggle')"
      >
        <!--
          Check glyph — small SVG so "done" is conveyed by shape as
          well as background color. 12px matches the prototype's
          IconCheck size in chat.jsx.
        -->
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
      <div class="task-inline-title">
        <slot name="title" />
      </div>
    </div>
    <div v-if="$slots.meta" class="task-inline-meta">
      <slot name="meta" />
    </div>
  </div>
</template>
