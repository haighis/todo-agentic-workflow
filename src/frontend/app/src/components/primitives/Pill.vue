<!--
  Port of .pill from src/frontend/styles/app.css:411–440.
-->
<script setup lang="ts">
type Variant = 'accent' | 'danger' | 'moss'

defineProps<{
  variant?: Variant
}>()
</script>

<template>
  <span :class="['pill', variant ? `pill--${variant}` : null]">
    <slot />
  </span>
</template>
