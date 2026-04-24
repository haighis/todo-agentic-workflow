<!--
  StreamingCursor — blinking caret appended to an in-flight streaming
  bubble (plan-008 Phase 3). CSS-only animation that respects
  prefers-reduced-motion.
-->
<script setup lang="ts">
import './StreamingCursor.css'
</script>

<template>
  <span class="streaming-cursor" aria-hidden="true" />
</template>
