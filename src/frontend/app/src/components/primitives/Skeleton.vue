<!--
  Skeleton — neutral loading placeholder row. Width defaults to 100%, a
  `width` prop lets callers vary (the prototype uses 80%, 60%, 40% for a
  "staircase" shimmer effect).
-->
<script setup lang="ts">
withDefaults(
  defineProps<{
    width?: string
    height?: string
  }>(),
  { width: '100%', height: '14px' },
)
</script>

<template>
  <div
    class="skeleton-row"
    :style="{ width, height }"
    aria-hidden="true"
  />
</template>

<style scoped>
.skeleton-row {
  border-radius: 8px;
  background: linear-gradient(
    90deg,
    var(--linen) 0%,
    var(--sand) 50%,
    var(--linen) 100%
  );
  background-size: 200% 100%;
  animation: skeleton-shimmer 1.4s ease-in-out infinite;
}

@keyframes skeleton-shimmer {
  0% { background-position: 100% 0; }
  100% { background-position: -100% 0; }
}

@media (prefers-reduced-motion: reduce) {
  .skeleton-row {
    animation: none;
  }
}
</style>
