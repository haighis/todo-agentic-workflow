<!--
  Port of .icon-btn from src/frontend/styles/app.css:239–251.
  `aria-label` is a required prop so keyboard / AT users always get a
  meaningful name (the icon alone conveys no text).
-->
<script setup lang="ts">
defineProps<{
  ariaLabel: string
  type?: 'button' | 'submit' | 'reset'
  disabled?: boolean
}>()
</script>

<template>
  <button :type="type ?? 'button'" class="icon-btn" :aria-label="ariaLabel" :disabled="disabled">
    <slot />
  </button>
</template>
