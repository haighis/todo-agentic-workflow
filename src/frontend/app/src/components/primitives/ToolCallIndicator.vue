<!--
  ToolCallIndicator — inline pill that reports tool-call progress in a
  streaming agent turn (plan-008 Phase 3). States:
    running  → accent pill + spinner + "Doing {toolName}…"
    complete → accent pill + ✓ + "Did {toolName}"
    error    → danger pill + ⚠ + "Failed {toolName}"
  The spinner keyframe animation respects prefers-reduced-motion.
-->
<script setup lang="ts">
import { computed } from 'vue'
import Pill from './Pill.vue'
import './ToolCallIndicator.css'

type Status = 'running' | 'complete' | 'error'

const props = withDefaults(
  defineProps<{
    toolName: string
    status?: Status
  }>(),
  { status: 'running' },
)

const variant = computed<'accent' | 'danger'>(() =>
  props.status === 'error' ? 'danger' : 'accent',
)

const label = computed(() => {
  if (props.status === 'complete') return `Did ${props.toolName}`
  if (props.status === 'error') return `Failed ${props.toolName}`
  return `Doing ${props.toolName}…`
})
</script>

<template>
  <Pill :variant="variant" :data-status="status">
    <span v-if="status === 'running'" class="tool-call-indicator-spinner" aria-hidden="true" />
    <span v-else-if="status === 'complete'" class="tool-call-indicator-check" aria-hidden="true"
      >✓</span
    >
    <span v-else class="tool-call-indicator-error" aria-hidden="true">!</span>
    {{ label }}
  </Pill>
</template>
