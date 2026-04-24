<!--
  Lightweight modal for destructive confirmations (plan-008 T36 delete).
-->
<script setup lang="ts">
defineProps<{
  open: boolean
  title: string
  message: string
  confirmLabel?: string
  dangerous?: boolean
}>()

defineEmits<{
  confirm: []
  cancel: []
}>()
</script>

<template>
  <Teleport to="body">
    <div
      v-if="open"
      class="confirm-overlay"
      role="dialog"
      aria-modal="true"
      :aria-labelledby="'confirm-title'"
      @click.self="$emit('cancel')"
    >
      <div class="confirm-sheet">
        <h2 id="confirm-title" class="confirm-title">{{ title }}</h2>
        <p class="confirm-msg">{{ message }}</p>
        <div class="confirm-actions">
          <button type="button" class="confirm-btn ghost" @click="$emit('cancel')">Cancel</button>
          <button
            type="button"
            :class="['confirm-btn', dangerous ? 'danger' : 'primary']"
            @click="$emit('confirm')"
          >
            {{ confirmLabel ?? 'OK' }}
          </button>
        </div>
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.confirm-overlay {
  position: fixed;
  inset: 0;
  z-index: 1200;
  background: rgba(24, 18, 35, 0.45);
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 24px;
}

.confirm-sheet {
  width: 100%;
  max-width: 400px;
  border-radius: 14px;
  padding: 20px 22px;
  background: var(--linen);
  border: 1px solid var(--stone);
  box-shadow: var(--shadow-lg, 0 18px 36px rgba(24, 18, 35, 0.18));
}

.confirm-title {
  margin: 0 0 8px;
  font-family: var(--font-display);
  font-size: 18px;
  font-weight: 600;
  color: var(--ink-deep);
}

.confirm-msg {
  margin: 0 0 18px;
  font-family: var(--font-body);
  font-size: 14px;
  line-height: 1.45;
  color: var(--ink);
}

.confirm-actions {
  display: flex;
  justify-content: flex-end;
  gap: 10px;
}

.confirm-btn {
  font-family: var(--font-body);
  font-size: 14px;
  font-weight: 500;
  padding: 9px 16px;
  border-radius: 10px;
  border: 1px solid transparent;
  cursor: pointer;
}

.confirm-btn.ghost {
  background: transparent;
  border-color: var(--stone);
  color: var(--ink);
}

.confirm-btn.primary {
  background: var(--violet-600);
  color: white;
}

.confirm-btn.danger {
  background: var(--danger-bg, #b91c1c);
  color: white;
}
</style>
