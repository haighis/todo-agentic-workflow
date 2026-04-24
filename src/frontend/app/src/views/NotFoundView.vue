<!--
  NotFoundView — unknown routes (plan-008 T42).
-->
<script setup lang="ts">
import { RouterLink } from 'vue-router'
</script>

<template>
  <main id="main" class="not-found-view">
    <h1 class="nf-title">Page not found</h1>
    <p class="nf-body">That path doesn't exist in Violet.</p>
    <RouterLink class="nf-link" to="/today">Go to Today</RouterLink>
  </main>
</template>

<style scoped>
.not-found-view {
  max-width: 480px;
  margin: 12vh auto;
  padding: 24px;
  text-align: center;
}

.nf-title {
  font-family: var(--font-display);
  font-size: 26px;
  margin: 0 0 10px;
  color: var(--ink-deep);
}

.nf-body {
  margin: 0 0 16px;
  color: var(--clay-500);
}

.nf-link {
  color: var(--violet-600);
  font-weight: 500;
}
</style>
