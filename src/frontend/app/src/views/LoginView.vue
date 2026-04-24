<script setup lang="ts">
// Live login view — POSTs (form-style, browser-followed) to the backend's
// /auth/login/{provider} endpoints. Cookie session means we never see the
// token; the OAuth flow redirects back to the SPA already authed.
//
// `/login` is public, so the router guard never runs whoami here — when the API
// uses Development auth bypass (Auth:Enabled=false), we still need to detect an
// existing session and leave this page (otherwise you're stuck with OAuth CTAs).
import { computed, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import endpoints from '../api/endpoints'
import { useAuthStore } from '../stores/auth'

const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()
const { t } = useI18n()

const returnUrl = computed(() => {
  const raw = route.query.returnUrl
  return typeof raw === 'string' ? raw : '/'
})

/** Same-origin relative path only — avoids open redirects. */
const safeReturnUrl = computed(() => {
  const u = returnUrl.value.trim()
  if (!u.startsWith('/') || u.startsWith('//') || u.startsWith('/\\')) return '/'
  return u
})

onMounted(async () => {
  await authStore.loadSession()
  if (authStore.isAuthenticated) {
    await router.replace(safeReturnUrl.value)
  }
})

/** Google is enabled only as an Auth0 connection; the API exposes a single OIDC scheme. */
const signInUrl = computed(() => endpoints.auth.loginUrl('Auth0', returnUrl.value))
</script>

<template>
  <main class="login-view">
    <h1>{{ t('login.title') }}</h1>
    <p>{{ t('login.subtitle') }}</p>
    <div class="login-providers">
      <a class="login-button" :href="signInUrl" data-test="login-auth0-google">
        {{ t('login.google') }}
      </a>
    </div>
  </main>
</template>

<style scoped>
.login-view {
  max-width: 420px;
  margin: 8vh auto;
  padding: 24px;
  font-family: var(--font-body, system-ui);
  color: var(--ink, #2a2a2a);
}
.login-providers {
  display: flex;
  flex-direction: column;
  gap: 12px;
  margin-top: 24px;
}
.login-button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 44px;
  padding: 0 16px;
  border: 1px solid var(--border, #ddd);
  border-radius: 12px;
  text-decoration: none;
  color: inherit;
  background: var(--bone, #faf8f4);
  font-size: 15px;
}
.login-button:focus-visible {
  outline: 2px solid var(--violet-600, #7c3aed);
  outline-offset: 2px;
}
</style>
