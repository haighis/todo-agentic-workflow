// Pinia store for server-side notification preferences (plan-008 Phase 2).
//
// IMPORTANT: this is distinct from the `usePreferences` composable in
// src/composables/, which owns the design-token preferences (accent +
// bubble) persisted to localStorage. This one is the user-editable
// notification-channel settings persisted server-side.

import { defineStore } from 'pinia'
import { useMutation, useQuery, useQueryClient } from '@tanstack/vue-query'

import endpoints from '../api/endpoints'
import type {
  ChannelBinding,
  NotificationPreference,
  UpdateChannelBindingInput,
} from '../api/types'

export const NOTIFICATION_PREFS_QUERY_KEY = ['notification-preferences'] as const

export const usePreferencesStore = defineStore('notification-preferences', () => {
  const queryClient = useQueryClient()

  function usePreferencesQuery() {
    return useQuery<NotificationPreference>({
      queryKey: NOTIFICATION_PREFS_QUERY_KEY,
      queryFn: () => endpoints.notificationPreferences.get(),
    })
  }

  function invalidate(): Promise<void> {
    return queryClient
      .invalidateQueries({ queryKey: NOTIFICATION_PREFS_QUERY_KEY })
      .then(() => undefined)
  }

  const updateChannelMutation = useMutation({
    mutationFn: (input: { channelBindingId: string } & UpdateChannelBindingInput) =>
      endpoints.notificationPreferences.updateChannel(input) as Promise<ChannelBinding>,
    onSuccess: () => invalidate(),
  })

  const testDeliveryMutation = useMutation({
    mutationFn: (channelBindingId: string) =>
      endpoints.notificationPreferences.testDelivery({ channelBindingId }),
  })

  const startSmsVerificationMutation = useMutation({
    mutationFn: (params: { channelBindingId: string; phoneNumber: string }) =>
      endpoints.notificationPreferences.startSmsVerification(params),
  })

  const confirmSmsVerificationMutation = useMutation({
    mutationFn: (params: { channelBindingId: string; code: string }) =>
      endpoints.notificationPreferences.confirmSmsVerification(params),
    onSuccess: () => invalidate(),
  })

  return {
    usePreferencesQuery,
    invalidate,
    updateChannel: updateChannelMutation,
    testDelivery: testDeliveryMutation,
    startSmsVerification: startSmsVerificationMutation,
    confirmSmsVerification: confirmSmsVerificationMutation,
  }
})

/** Alias matching plan-008 naming ("useNotificationPreferencesStore"). */
export const useNotificationPreferencesStore = usePreferencesStore
