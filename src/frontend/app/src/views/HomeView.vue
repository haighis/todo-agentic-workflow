<script setup lang="ts">
import { useAppStore } from '../stores/app-store'

const app = useAppStore()
</script>

<template>
  <main class="home-view">
    <h1>Violet &mdash; Sprint 0 scaffold</h1>
    <p v-if="app.ready">App store is ready.</p>
  </main>
</template>

<style scoped>
.home-view {
  padding: var(--space-6, 1.5rem);
  font-family: var(--font-family-base, system-ui, sans-serif);
  color: var(--color-text, #2a2a2a);
  background: var(--color-bone, #faf8f4);
  min-height: 100vh;
}

.home-view h1 {
  font-size: var(--font-size-xl, 1.5rem);
  margin-bottom: var(--space-4, 1rem);
  color: var(--color-violet, #7c3aed);
}
</style>
