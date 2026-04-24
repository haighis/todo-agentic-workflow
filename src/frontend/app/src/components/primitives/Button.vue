<!--
  Port of .btn from src/frontend/styles/app.css:840–858.
  DOM + class names are the contract; internal structure may vary.
-->
<script setup lang="ts">
type Variant = 'primary' | 'ghost' | 'accent'

defineProps<{
  variant?: Variant
  type?: 'button' | 'submit' | 'reset'
  disabled?: boolean
}>()
</script>

<template>
  <button
    :type="type ?? 'button'"
    :class="['btn', variant ? `btn--${variant}` : null]"
    :disabled="disabled"
  >
    <slot />
  </button>
</template>
