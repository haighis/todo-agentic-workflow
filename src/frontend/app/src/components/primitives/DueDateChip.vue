<!--
  DueDateChip — chip rendering a due-date label. When the due date is
  in the past, the pill flips to the danger variant per the prototype.
  Accepts an ISO date string OR a pre-formatted human label (the
  prototype's seed data uses labels like "Today" / "Tomorrow" so the
  component supports either).
-->
<script setup lang="ts">
import { computed } from 'vue'
import IconClock from '../icons/IconClock.vue'

const props = withDefaults(
  defineProps<{
    /** ISO 8601 string, or null when the todo has no due date. */
    dueDate?: string | null
    /** Optional override label when the caller pre-formats. */
    label?: string
    /**
     * Force the overdue treatment without re-running the date math.
     * Note: Vue 3 defaults an absent optional Boolean prop to `false` (the
     * "Boolean casting" rule), so we cannot distinguish "not set" from
     * "explicitly false" via the runtime value. We treat `true` as an
     * override that short-circuits the dueDate check, and otherwise fall
     * through to the date math — which is the intended Sprint-5 behaviour.
     */
    overdue?: boolean
  }>(),
  { dueDate: null, label: undefined, overdue: false },
)

const isOverdue = computed(() => {
  if (props.overdue === true) return true
  if (!props.dueDate) return false
  const ts = Date.parse(props.dueDate)
  if (Number.isNaN(ts)) return false
  return ts < Date.now()
})

const text = computed(() => {
  if (props.label) return props.label
  if (isOverdue.value) return 'Overdue'
  if (!props.dueDate) return ''
  const d = new Date(props.dueDate)
  if (Number.isNaN(d.getTime())) return ''
  return d.toLocaleDateString(undefined, { month: 'short', day: 'numeric' })
})

const classes = computed(() => ['pill', isOverdue.value ? 'pill--danger' : null])
</script>

<template>
  <span :class="classes">
    <IconClock :size="11" />
    {{ text }}
  </span>
</template>
