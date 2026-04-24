<!--
  TodoCheckbox — wraps the .task-inline-check shape from the prototype.
  Pure presentational: takes a `done` boolean, emits `toggle` on click.

  The done state is conveyed by both color AND a check glyph per
  ADR-004 §5 "Typography is never the only signal".
-->
<script setup lang="ts">
import IconCheck from '../icons/IconCheck.vue'

defineProps<{
  done: boolean
}>()

defineEmits<{
  toggle: []
}>()
</script>

<template>
  <button
    type="button"
    :class="['task-inline-check', done ? 'done' : null]"
    :aria-pressed="done ? 'true' : 'false'"
    aria-label="Complete task"
    @click="$emit('toggle')"
  >
    <IconCheck v-if="done" :size="12" />
  </button>
</template>
