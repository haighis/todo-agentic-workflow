<script setup lang="ts">
// Minimal complete-profile form: TZ picker only. Display-name editing
// lands in Sprint 5 (plan-008 T41 ProfileView).
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import endpoints from '../api/endpoints'
import { useAuthStore } from '../stores/auth'

const router = useRouter()
const auth = useAuthStore()
const { t } = useI18n()

// Best-effort default — Intl.DateTimeFormat returns an IANA zone in every
// modern browser we target.
const defaultTz =
  typeof Intl !== 'undefined' ? Intl.DateTimeFormat().resolvedOptions().timeZone : 'UTC'

const tz = ref<string>(defaultTz || 'UTC')
const isSaving = ref(false)
const errorMessage = ref<string | null>(null)

async function onSubmit(event: Event): Promise<void> {
  event.preventDefault()
  isSaving.value = true
  errorMessage.value = null
  try {
    const updated = await endpoints.me.update({ ianaTimeZone: tz.value })
    auth.user = updated
    await router.push('/today')
  } catch (err) {
    errorMessage.value = (err as Error)?.message ?? 'Could not save profile'
  } finally {
    isSaving.value = false
  }
}
</script>

<template>
  <main class="complete-profile-view">
    <h1>{{ t('completeProfile.title') }}</h1>
    <p>{{ t('completeProfile.subtitle') }}</p>
    <form @submit="onSubmit">
      <label>
        {{ t('completeProfile.timezone') }}
        <input v-model="tz" type="text" required minlength="3" />
      </label>
      <button type="submit" :disabled="isSaving">
        {{ t('completeProfile.save') }}
      </button>
      <p v-if="errorMessage" role="alert">{{ errorMessage }}</p>
    </form>
  </main>
</template>

<style scoped>
.complete-profile-view {
  max-width: 480px;
  margin: 8vh auto;
  padding: 24px;
  font-family: var(--font-body, system-ui);
}
form {
  display: flex;
  flex-direction: column;
  gap: 12px;
  margin-top: 16px;
}
input {
  min-height: 44px;
  padding: 0 12px;
  border: 1px solid var(--border, #ddd);
  border-radius: 8px;
  font-size: 15px;
}
button {
  min-height: 44px;
  padding: 0 16px;
  border-radius: 12px;
  border: 1px solid var(--violet-600, #7c3aed);
  background: var(--violet-600, #7c3aed);
  color: white;
  font-size: 15px;
  cursor: pointer;
}
button:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}
</style>
