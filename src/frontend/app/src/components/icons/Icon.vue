<!--
  Generic SVG wrapper used by every named icon (plan-008 T12 seam).
  Inherits color via currentColor; size flows through the `size` prop
  so the consumer doesn't have to author width/height pairs.
-->
<script setup lang="ts">
withDefaults(
  defineProps<{
    size?: number
    strokeWidth?: number
    fill?: boolean
  }>(),
  { size: 18, strokeWidth: 1.6, fill: false },
)
</script>

<template>
  <svg
    :width="size"
    :height="size"
    viewBox="0 0 24 24"
    :fill="fill ? 'currentColor' : 'none'"
    stroke="currentColor"
    :stroke-width="strokeWidth"
    stroke-linecap="round"
    stroke-linejoin="round"
    aria-hidden="true"
    focusable="false"
  >
    <slot />
  </svg>
</template>
