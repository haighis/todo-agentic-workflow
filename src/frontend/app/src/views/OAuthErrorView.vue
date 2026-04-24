<!--
  OAuthErrorView — /login/error (plan-008 T42). Shows ProblemDetails-style fields from query.
-->
<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink, useRoute } from 'vue-router'

const route = useRoute()

const title = computed(() => {
  const t = route.query.title ?? route.query.error
  return typeof t === 'string' && t.length > 0 ? t : 'Sign-in failed'
})

const detail = computed(() => {
  const d = route.query.detail ?? route.query.description ?? route.query.message
  return typeof d === 'string' ? d : ''
})
</script>

<template>
  <main class="oauth-error-view">
    <h1>{{ title }}</h1>
    <p v-if="detail">{{ detail }}</p>
    <p v-else class="muted">Something went wrong during authentication. Try again.</p>
    <RouterLink class="oauth-error-link" to="/login">Back to sign in</RouterLink>
  </main>
</template>

<style scoped>
.oauth-error-view {
  max-width: 440px;
  margin: 8vh auto;
  padding: 24px;
  font-family: var(--font-body, system-ui);
}

h1 {
  font-family: var(--font-display);
  font-size: 22px;
  margin: 0 0 12px;
}

.muted {
  color: var(--clay-500);
  margin: 0 0 16px;
}

.oauth-error-link {
  display: inline-flex;
  margin-top: 12px;
  color: var(--violet-600);
}
</style>
