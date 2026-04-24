<!--
  ReachView — /reach (plan-008 Phase 5). Renders one row per notification
  channel with an enabled toggle, address, quiet hours, daily cap, and
  a "Send test notification" action. SMS rows expose phone verification;
  Slack rows expose the OAuth-connect redirect.
-->
<script setup lang="ts">
import { computed, ref } from 'vue'

import Pill from '../components/primitives/Pill.vue'
import Button from '../components/primitives/Button.vue'
import Skeleton from '../components/primitives/Skeleton.vue'

import { useNotificationPreferencesStore } from '../stores/notificationPreferences'
import { FIELD_MAX_LENGTH } from '../config/fieldMaxLengths'
import endpoints from '../api/endpoints'
import type { ChannelBinding } from '../api/types'
import { useToast } from '../composables/useToast'

const prefs = useNotificationPreferencesStore()
const query = prefs.usePreferencesQuery()
const toast = useToast()

const channels = computed<ChannelBinding[]>(() => query.data.value?.channelBindings ?? [])

const smsVerificationState = ref<Record<string, { phase: 'idle' | 'awaitingCode'; phoneDraft: string; codeDraft: string }>>({})

function stateFor(id: string) {
  if (!smsVerificationState.value[id]) {
    smsVerificationState.value[id] = { phase: 'idle', phoneDraft: '', codeDraft: '' }
  }
  return smsVerificationState.value[id]
}

function onToggleEnabled(channel: ChannelBinding): void {
  prefs.updateChannel.mutate(
    { channelBindingId: channel.id, isEnabled: !channel.isEnabled },
    {
      onSuccess: () =>
        toast.show({
          message: `${channel.channel} ${!channel.isEnabled ? 'enabled' : 'disabled'}.`,
          variant: 'success',
        }),
      onError: (err: Error) =>
        toast.show({ message: err.message || 'Failed to update channel.', variant: 'danger' }),
    },
  )
}

function onSendTest(channel: ChannelBinding): void {
  prefs.testDelivery.mutate(channel.id, {
    onSuccess: () =>
      toast.show({ message: `Test sent to ${channel.channel}.`, variant: 'success' }),
    onError: (err: Error) =>
      toast.show({ message: err.message || 'Failed to send test.', variant: 'danger' }),
  })
}

function onConnectSlack(): void {
  if (typeof window === 'undefined') return
  window.location.href = endpoints.notificationPreferences.slackOAuthUrl()
}

function onStartVerify(channel: ChannelBinding): void {
  const s = stateFor(channel.id)
  const phone = s.phoneDraft.trim() || channel.address
  if (!phone) {
    toast.show({ message: 'Enter a phone number first.', variant: 'danger' })
    return
  }
  prefs.startSmsVerification.mutate(
    { channelBindingId: channel.id, phoneNumber: phone },
    {
      onSuccess: () => {
        s.phase = 'awaitingCode'
        toast.show({ message: 'Verification code sent.', variant: 'info' })
      },
      onError: (err: Error) =>
        toast.show({ message: err.message || 'Failed to start verification.', variant: 'danger' }),
    },
  )
}

function onConfirmVerify(channel: ChannelBinding): void {
  const s = stateFor(channel.id)
  const code = s.codeDraft.trim()
  if (!code) return
  prefs.confirmSmsVerification.mutate(
    { channelBindingId: channel.id, code },
    {
      onSuccess: () => {
        s.phase = 'idle'
        s.codeDraft = ''
        toast.show({ message: 'Phone verified.', variant: 'success' })
      },
      onError: (err: Error) =>
        toast.show({ message: err.message || 'Verification failed.', variant: 'danger' }),
    },
  )
}
</script>

<template>
  <main id="main" class="reach-view">
    <header class="reach-header">
      <h1 class="reach-title">Reach</h1>
      <p class="reach-sub">Where Violet can nudge you.</p>
    </header>

    <div v-if="query.isPending.value" class="reach-loading">
      <Skeleton width="48%" height="24px" />
      <Skeleton width="82%" />
      <Skeleton width="66%" />
    </div>

    <div v-else-if="query.isError.value" class="reach-error">
      <Pill variant="danger">{{ query.error.value?.message ?? "Couldn't load preferences." }}</Pill>
      <Button variant="primary" @click="() => prefs.invalidate()">Retry</Button>
    </div>

    <ul v-else class="reach-channels">
      <li v-for="ch in channels" :key="ch.id" class="reach-channel">
        <div class="reach-channel-head">
          <div>
            <div class="reach-channel-title">{{ ch.channel }}</div>
            <div class="reach-channel-addr">{{ ch.address || '(not set)' }}</div>
          </div>
          <label class="reach-toggle">
            <input
              type="checkbox"
              :checked="ch.isEnabled"
              :aria-label="`Enable ${ch.channel}`"
              @change="() => onToggleEnabled(ch)"
            />
            <span>{{ ch.isEnabled ? 'On' : 'Off' }}</span>
          </label>
        </div>

        <div class="reach-channel-meta">
          <span class="reach-meta-pair">
            <span class="reach-meta-label">Quiet hours</span>
            <span class="reach-meta-value">
              {{ ch.quietHoursStartLocal ?? '—' }}–{{ ch.quietHoursEndLocal ?? '—' }}
            </span>
          </span>
          <span class="reach-meta-pair">
            <span class="reach-meta-label">Daily cap</span>
            <span class="reach-meta-value">{{ ch.dailyCap }}</span>
          </span>
        </div>

        <div class="reach-channel-actions">
          <Button variant="ghost" @click="() => onSendTest(ch)">Send test notification</Button>

          <template v-if="ch.channel === 'Slack'">
            <Button variant="ghost" @click="onConnectSlack">Connect Slack</Button>
          </template>

          <template v-if="ch.channel === 'Sms'">
            <template v-if="stateFor(ch.id).phase === 'idle'">
              <input
                v-model="stateFor(ch.id).phoneDraft"
                class="reach-input"
                type="tel"
                :placeholder="ch.address || '+1 555 0100'"
                aria-label="Phone number"
                :maxlength="FIELD_MAX_LENGTH.verificationAddress"
              />
              <Button variant="ghost" @click="() => onStartVerify(ch)">Verify phone</Button>
            </template>
            <template v-else>
              <input
                v-model="stateFor(ch.id).codeDraft"
                class="reach-input"
                type="text"
                inputmode="numeric"
                placeholder="123456"
                aria-label="Verification code"
                :maxlength="FIELD_MAX_LENGTH.smsVerificationCode"
              />
              <Button variant="primary" @click="() => onConfirmVerify(ch)">Confirm</Button>
            </template>
          </template>
        </div>
      </li>
    </ul>
  </main>
</template>

<style scoped>
.reach-view {
  max-width: 680px;
  margin: 0 auto;
  padding: 14px 20px 80px;
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.reach-header {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.reach-title {
  font-family: var(--font-display);
  font-size: 28px;
  font-weight: 500;
  letter-spacing: -0.02em;
  color: var(--ink-deep);
  margin: 0;
}

.reach-sub {
  font-family: var(--font-body);
  color: var(--clay-500);
  margin: 0;
}

.reach-channels {
  list-style: none;
  padding: 0;
  margin: 0;
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.reach-channel {
  padding: 14px 16px;
  border: 1px solid var(--stone);
  border-radius: 14px;
  background: var(--linen);
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.reach-channel-head {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 12px;
}

.reach-channel-title {
  font-family: var(--font-display);
  font-size: 18px;
  color: var(--ink-deep);
}

.reach-channel-addr {
  font-family: var(--font-mono, monospace);
  font-size: 12px;
  color: var(--clay-500);
}

.reach-toggle {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-family: var(--font-body);
  font-size: 13px;
  color: var(--clay-500);
  cursor: pointer;
}

.reach-channel-meta {
  display: flex;
  gap: 18px;
  flex-wrap: wrap;
}

.reach-meta-pair {
  display: inline-flex;
  flex-direction: column;
}

.reach-meta-label {
  font-size: 10px;
  letter-spacing: 0.12em;
  text-transform: uppercase;
  color: var(--clay-500);
}

.reach-meta-value {
  font-family: var(--font-body);
  font-size: 13px;
  color: var(--ink);
}

.reach-channel-actions {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  align-items: center;
}

.reach-input {
  font-family: var(--font-body);
  font-size: 13px;
  padding: 8px 10px;
  border-radius: 8px;
  border: 1px solid var(--stone);
  background: var(--bone);
  color: var(--ink);
}

.reach-loading,
.reach-error {
  display: flex;
  flex-direction: column;
  gap: 10px;
  align-items: flex-start;
}
</style>
