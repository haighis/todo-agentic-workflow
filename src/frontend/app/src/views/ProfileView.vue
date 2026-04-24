<!--
  ProfileView — /settings/profile (plan-008 T41). Display name + IANA TZ + sign out.
-->
<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { useQuery } from '@tanstack/vue-query'

import Button from '../components/primitives/Button.vue'
import Pill from '../components/primitives/Pill.vue'
import Skeleton from '../components/primitives/Skeleton.vue'

import { FIELD_MAX_LENGTH } from '../config/fieldMaxLengths'
import endpoints from '../api/endpoints'
import { useAuthStore } from '../stores/auth'

const router = useRouter()
const auth = useAuthStore()

const COMMON_TIMEZONES = [
  'UTC',
  'America/New_York',
  'America/Chicago',
  'America/Denver',
  'America/Los_Angeles',
  'America/Toronto',
  'America/Vancouver',
  'Europe/London',
  'Europe/Paris',
  'Europe/Berlin',
  'Asia/Tokyo',
  'Asia/Singapore',
  'Australia/Sydney',
  'Pacific/Auckland',
] as const

const meQuery = useQuery({
  queryKey: ['me', 'profile-page'],
  queryFn: () => endpoints.me.get(),
})

const displayName = ref('')
const timezone = ref('UTC')

watch(
  () => meQuery.data.value,
  (u) => {
    if (!u) return
    displayName.value = u.displayName
    timezone.value = u.ianaTimeZone || 'UTC'
  },
  { immediate: true },
)

const browserTz =
  typeof Intl !== 'undefined' ? Intl.DateTimeFormat().resolvedOptions().timeZone : null

const tzOptions = computed((): string[] => {
  const base: string[] = [...COMMON_TIMEZONES]
  if (browserTz && !base.includes(browserTz)) base.unshift(browserTz)
  return base
})

const saving = ref(false)
const errorMessage = ref<string | null>(null)

async function onSave(ev: Event): Promise<void> {
  ev.preventDefault()
  saving.value = true
  errorMessage.value = null
  try {
    const updated = await endpoints.me.update({
      displayName: displayName.value.trim(),
      ianaTimeZone: timezone.value,
    })
    auth.user = updated
  } catch (err) {
    errorMessage.value = (err as Error)?.message ?? 'Could not save profile'
  } finally {
    saving.value = false
  }
}

async function onSignOut(): Promise<void> {
  await auth.signOut()
  await router.push('/login')
}
</script>

<template>
  <main id="main" class="profile-view">
    <h1 class="profile-title">Profile</h1>

    <div v-if="meQuery.isPending.value" class="profile-loading">
      <Skeleton width="40%" />
      <Skeleton width="100%" height="44px" />
    </div>

    <div v-else-if="meQuery.isError.value" class="profile-error">
      <Pill variant="danger">{{ meQuery.error.value?.message ?? "Couldn't load profile." }}</Pill>
    </div>

    <form v-else class="profile-form" @submit="onSave">
      <label class="profile-field">
        <span class="profile-label">Display name</span>
        <input
          v-model="displayName"
          class="profile-input"
          type="text"
          required
          :maxlength="FIELD_MAX_LENGTH.displayName"
        />
      </label>

      <label class="profile-field">
        <span class="profile-label">Time zone</span>
        <select v-model="timezone" class="profile-input">
          <option v-for="tz in tzOptions" :key="tz" :value="tz">{{ tz }}</option>
        </select>
      </label>

      <div class="profile-actions">
        <Button type="submit" variant="primary" :disabled="saving">
          {{ saving ? 'Saving…' : 'Save changes' }}
        </Button>
      </div>
      <p v-if="errorMessage" class="profile-alert" role="alert">{{ errorMessage }}</p>
    </form>

    <section class="profile-danger" aria-labelledby="sign-out-heading">
      <h2 id="sign-out-heading" class="profile-sub">Session</h2>
      <Button type="button" variant="ghost" @click="onSignOut">Sign out</Button>
    </section>
  </main>
</template>

<style scoped>
.profile-view {
  max-width: 520px;
  margin: 0 auto;
  padding: 8px 2px 48px;
}

.profile-title {
  font-family: var(--font-display);
  font-size: 28px;
  font-weight: 500;
  color: var(--ink-deep);
  margin: 0 0 20px;
}

.profile-loading {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.profile-form {
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.profile-field {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.profile-label {
  font-size: 12px;
  font-weight: 600;
  color: var(--clay-500);
}

.profile-input {
  font-family: var(--font-body);
  font-size: 15px;
  padding: 10px 12px;
  border-radius: 10px;
  border: 1px solid var(--stone);
  background: var(--linen);
  color: var(--ink);
}

.profile-actions {
  margin-top: 4px;
}

.profile-alert {
  margin: 0;
  font-size: 14px;
  color: #b91c1c;
}

.profile-danger {
  margin-top: 36px;
  padding-top: 24px;
  border-top: 1px dashed var(--stone);
}

.profile-sub {
  margin: 0 0 10px;
  font-family: var(--font-display);
  font-size: 16px;
  color: var(--ink-deep);
}
</style>
