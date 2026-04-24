<!-- plan-008 T47 — dev-only diagnostics; tree-shaken from production builds. -->
<script setup lang="ts">
import { computed, ref } from 'vue'
import { useQueryClient } from '@tanstack/vue-query'

import { useAuthStore } from '../../stores/auth'

const open = ref(false)
const auth = useAuthStore()
const qc = useQueryClient()

const snapshot = computed(() => ({
  user: auth.user,
  authLoading: auth.isLoading,
  queryKeys: qc
    .getQueryCache()
    .getAll()
    .slice(0, 40)
    .map((q) => q.queryKey),
}))
</script>

<template>
  <div v-if="open" class="diag-panel" role="dialog" aria-label="Diagnostics">
    <div class="diag-panel-head">
      <span>Diagnostics</span>
      <button type="button" class="diag-close" @click="open = false">Close</button>
    </div>
    <pre class="diag-pre">{{ JSON.stringify(snapshot, null, 2) }}</pre>
  </div>
  <button type="button" class="diag-fab" aria-label="Open diagnostics" @click="open = !open">
    diag
  </button>
</template>

<style scoped>
.diag-fab {
  position: fixed;
  right: 12px;
  bottom: 12px;
  z-index: 9999;
  font-size: 11px;
  padding: 6px 10px;
  border-radius: 8px;
  border: 1px solid var(--stone);
  background: var(--linen);
  color: var(--clay-500);
  cursor: pointer;
  font-family: var(--font-mono, monospace);
}

.diag-panel {
  position: fixed;
  right: 12px;
  bottom: 48px;
  z-index: 9999;
  width: min(420px, calc(100vw - 24px));
  max-height: min(70vh, 520px);
  overflow: auto;
  border-radius: 12px;
  border: 1px solid var(--stone);
  background: var(--bone);
  box-shadow: 0 12px 40px rgba(0, 0, 0, 0.12);
}

.diag-panel-head {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 8px 10px;
  font-family: var(--font-body);
  font-size: 13px;
  color: var(--ink-deep);
  border-bottom: 1px solid var(--stone);
}

.diag-close {
  border: 0;
  background: transparent;
  color: var(--violet-600);
  cursor: pointer;
  font-size: 12px;
}

.diag-pre {
  margin: 0;
  padding: 10px;
  font-size: 11px;
  line-height: 1.45;
  overflow: auto;
  font-family: var(--font-mono, monospace);
  color: var(--ink);
}
</style>
