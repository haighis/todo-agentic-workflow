<!--
  Toast host (plan-008 Phase 6 / T6). Mounted at the app root via
  <Teleport to="body">. Renders the shared queue from useToast() as
  dismissible pill-shaped banners stacked in the bottom-right.

  Variants map to the existing .pill tokens so no new colors leak in:
    info    -> neutral surface
    success -> moss
    danger  -> danger
-->
<script setup lang="ts">
import { useToast } from '../../composables/useToast'

const { toasts, dismiss } = useToast()
</script>

<template>
  <Teleport to="body">
    <div class="toast-host" role="status" aria-live="polite">
      <div
        v-for="t in toasts"
        :key="t.id"
        :class="['toast', `toast--${t.variant}`]"
      >
        <span class="toast-msg">{{ t.message }}</span>
        <button
          type="button"
          class="toast-close"
          aria-label="Dismiss notification"
          @click="dismiss(t.id)"
        >
          ×
        </button>
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.toast-host {
  position: fixed;
  right: max(16px, env(safe-area-inset-right));
  bottom: max(16px, env(safe-area-inset-bottom));
  display: flex;
  flex-direction: column;
  gap: 8px;
  z-index: 100;
  pointer-events: none;
}

.toast {
  display: inline-flex;
  align-items: center;
  gap: 10px;
  padding: 10px 14px;
  border-radius: 999px;
  background: var(--linen);
  color: var(--ink);
  box-shadow: 0 10px 28px -12px oklch(0% 0 0 / 0.25);
  font-family: var(--font-body);
  font-size: 13px;
  font-weight: 500;
  max-width: min(92vw, 420px);
  pointer-events: auto;
  border: 1px solid var(--stone);
}

.toast--success {
  background: oklch(92% 0.035 140deg);
  color: var(--ink);
  border-color: var(--moss);
}

.toast--danger {
  background: oklch(92% 0.04 28deg);
  color: var(--ink-deep);
  border-color: var(--danger);
}

.toast-msg {
  white-space: pre-wrap;
}

.toast-close {
  appearance: none;
  background: transparent;
  border: 0;
  cursor: pointer;
  font-size: 18px;
  line-height: 1;
  color: inherit;
  padding: 0 2px;
  opacity: 0.7;
}

.toast-close:hover,
.toast-close:focus {
  opacity: 1;
}
</style>
