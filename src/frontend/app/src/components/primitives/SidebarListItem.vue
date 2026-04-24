<!--
  SidebarListItem — desktop sidebar row (plan-008 Phase 3).
  Renders as a <button>; navigation is handled by the parent (typically
  wrapping it in <RouterLink>). Active state sets aria-current="page" so
  assistive tech announces the selection.
  Shape mirrors .desk-side-item from src/frontend/styles/app.css:724–747.
-->
<script setup lang="ts">
import { computed } from 'vue'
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
    <slot name="icon" />
    <span class="sidebar-item-label">{{ label }}</span>
    <span v-if="typeof count === 'number'" class="sidebar-item-count">{{ count }}</span>
  </button>
</template>
