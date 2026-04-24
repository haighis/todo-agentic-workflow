<!--
  Avatar — round profile glyph (plan-008 Phase 3).
  Renders an <img> when imageUrl is provided; otherwise falls back to
  initials drawn from the first two word-initials of `name`.
-->
<script setup lang="ts">
import { computed } from 'vue'
import './Avatar.css'

type Size = 'sm' | 'md'

const props = withDefaults(
  defineProps<{
    name: string
    imageUrl?: string | null
    size?: Size
  }>(),
  { imageUrl: null, size: 'md' },
)

const initials = computed(() => {
  const parts = props.name.trim().split(/\s+/).filter(Boolean)
  if (parts.length === 0) return '?'
  const first = parts[0]?.[0] ?? ''
  const second = parts[1]?.[0] ?? ''
  return (first + second).toUpperCase()
})

const classes = computed(() => ['avatar', `avatar--${props.size}`])
</script>

<template>
  <span :class="classes">
    <img v-if="imageUrl" :src="imageUrl" :alt="name" />
    <template v-else>{{ initials }}</template>
  </span>
</template>
