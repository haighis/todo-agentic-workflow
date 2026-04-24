// Pinia auth store (plan-008 Phase 2 / T13).
//
// Owns the current `User` (from `/api/v1/me`) and exposes:
//   - `loadSession()` — fetches /me, populates state, no-op on failure.
//   - `signOut()`     — POSTs /auth/logout and clears state.
//   - `isAuthenticated` — derived flag.
//
// Listens for the `auth:unauthorized` event dispatched by the API client
// on a 401 and clears state immediately so the next render redirects to
// /login (the router guard handles the actual navigation).

import { computed, ref } from 'vue'
import { defineStore } from 'pinia'

import {
  ApiError,
  AUTH_UNAUTHORIZED_EVENT,
  clearSessionAntiforgery,
  primeRequestVerificationForSession,
} from '../api/client'
import endpoints from '../api/endpoints'
import type { User } from '../api/types'

export const useAuthStore = defineStore('auth', () => {
  const user = ref<User | null>(null)
  const isLoading = ref(false)
  const lastError = ref<ApiError | null>(null)

  const isAuthenticated = computed(() => user.value !== null)

  async function loadSession(): Promise<User | null> {
    isLoading.value = true
    lastError.value = null
    try {
      const me = await endpoints.me.get()
      user.value = me
      void primeRequestVerificationForSession()
      return me
    } catch (err) {
      if (err instanceof ApiError) {
        lastError.value = err
        if (err.status === 401) user.value = null
      }
      return null
    } finally {
      isLoading.value = false
    }
  }

  async function signOut(): Promise<void> {
    try {
      await endpoints.auth.logout()
    } catch (err) {
      // Even if logout 500s we still clear local state — the cookie may
      // already be invalid and we don't want to leave the user wedged.
      if (err instanceof ApiError) lastError.value = err
    } finally {
      user.value = null
      clearSessionAntiforgery()
    }
  }

  function clearSession(): void {
    user.value = null
    clearSessionAntiforgery()
  }

  // Wire the global 401 event. Tests can call `clearSession()` directly,
  // but real app usage relies on the listener — `apiFetch` dispatches the
  // event from any call site that hits a 401.
  if (typeof window !== 'undefined') {
    window.addEventListener(AUTH_UNAUTHORIZED_EVENT, () => {
      user.value = null
    })
  }

  return {
    user,
    isLoading,
    lastError,
    isAuthenticated,
    loadSession,
    signOut,
    clearSession,
  }
})
