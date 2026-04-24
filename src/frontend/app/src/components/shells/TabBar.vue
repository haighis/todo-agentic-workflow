<!--
  Port of .tabbar / .tabbar-item / .tabbar-item.active from
  src/frontend/styles/app.css:522–545.

  Items render as <button> so keyboard users get focus/activation for
  free; the active item receives aria-current="page" for assistive tech.
  The `icon` prop is accepted as `unknown` so callers can pass either a
  Vue component or a prerendered VNode/string — the shell stays
  icon-library-agnostic per ADR-004.
-->
<script setup lang="ts">
import { computed, type Component } from 'vue'

export interface TabItem {
  id: string
  label: string
  icon?: unknown
}

const props = defineProps<{
  items: TabItem[]
  active: string
}>()

const emit = defineEmits<{
  'update:active': [id: string]
}>()

function onSelect(id: string) {
  if (id !== props.active) emit('update:active', id)
}

const items = computed(() => props.items)
</script>

<template>
  <nav class="tabbar" role="tablist">
    <button
      v-for="item in items"
      :key="item.id"
      type="button"
      role="tab"
      :class="['tabbar-item', item.id === active ? 'active' : null]"
      :aria-current="item.id === active ? 'page' : undefined"
      :aria-selected="item.id === active ? 'true' : 'false'"
      @click="onSelect(item.id)"
    >
      <component :is="item.icon as Component" v-if="item.icon" />
      <span>{{ item.label }}</span>
    </button>
  </nav>
</template>
