<!--
  SidebarGoalItem — italic + smaller variant of SidebarListItem used in
  the Goals section of the desktop sidebar (plan-008 Phase 3).
  Defaults to the Target glyph if no `icon` slot is supplied.
-->
<script setup lang="ts">
import { computed } from 'vue'
import IconTarget from '../icons/IconTarget.vue'
import './SidebarListItem.css'

const props = defineProps<{
  label: string
  active: boolean
  count?: number
}>()

defineEmits<{
  click: [ev: MouseEvent]
}>()

const classes = computed(() => [
  'desk-side-item',
  'sidebar-item',
  'sidebar-item--goal',
  props.active ? 'sidebar-item--active' : null,
])
</script>

<template>
  <button
    type="button"
    :class="classes"
    :aria-current="active ? 'page' : undefined"
    @click="(ev) => $emit('click', ev)"
  >
    <slot name="icon">
      <IconTarget :size="13" />
    </slot>
    <span class="sidebar-item-label">{{ label }}</span>
    <span v-if="typeof count === 'number'" class="sidebar-item-count">{{ count }}</span>
  </button>
</template>
