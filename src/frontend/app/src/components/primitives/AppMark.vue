<!--
  Port of .app-mark from src/frontend/styles/app.css:202–216.
  `size='md'` matches the inline override used in the desktop brand at
  components/desktop.jsx:23.
-->
<script setup lang="ts">
type Size = 'sm' | 'md'

withDefaults(
  defineProps<{
    size?: Size
  }>(),
  { size: 'sm' },
)
</script>

<template>
  <div :class="['app-mark', size === 'md' ? 'app-mark--md' : null]">
    <slot>V</slot>
  </div>
</template>
