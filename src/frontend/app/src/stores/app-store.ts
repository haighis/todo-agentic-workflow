import { ref } from 'vue'
import { defineStore } from 'pinia'

/**
 * Placeholder app-level store for Sprint 0.
 * Real state (current user, feature flags, etc.) will live here.
 */
export const useAppStore = defineStore('app', () => {
  const ready = ref(true)

  return {
    ready,
  }
})
