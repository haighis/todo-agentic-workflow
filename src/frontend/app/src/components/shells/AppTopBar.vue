<!--
  AppTopBar — horizontal header used by both shells (plan-008 Phase 4).
  Exposes a `title` slot, an `actions` slot, and renders a user menu
  (avatar trigger + Sign-out action) bound to the auth store.
-->
<script setup lang="ts">
import { computed, onBeforeUnmount, ref } from 'vue'
import Avatar from '../primitives/Avatar.vue'
import { useAuthStore } from '../../stores/auth'
import './AppTopBar.css'

const auth = useAuthStore()
const open = ref(false)
const rootRef = ref<HTMLElement | null>(null)

const displayName = computed(() => auth.user?.displayName ?? 'Guest')

function toggleMenu(): void {
  open.value = !open.value
}

async function onSignOut(): Promise<void> {
  open.value = false
  await auth.signOut()
}

function onDocClick(ev: MouseEvent): void {
  if (!open.value) return
  const root = rootRef.value
  if (root && ev.target instanceof Node && !root.contains(ev.target)) {
    open.value = false
  }
}

function onKey(ev: KeyboardEvent): void {
  if (ev.key === 'Escape' && open.value) open.value = false
}

if (typeof window !== 'undefined') {
  window.addEventListener('click', onDocClick)
  window.addEventListener('keydown', onKey)
}

onBeforeUnmount(() => {
  if (typeof window !== 'undefined') {
    window.removeEventListener('click', onDocClick)
    window.removeEventListener('keydown', onKey)
  }
})
</script>

<template>
  <header class="app-top-bar">
    <div class="app-top-bar-title">
      <slot name="title" />
    </div>
    <div class="app-top-bar-actions">
      <slot name="actions" />
      <div ref="rootRef" class="app-top-bar-user">
        <button
          type="button"
          class="app-top-bar-user-btn"
          :aria-expanded="open ? 'true' : 'false'"
          aria-haspopup="menu"
          aria-label="Account menu"
          @click.stop="toggleMenu"
        >
          <Avatar :name="displayName" size="sm" />
        </button>
        <div v-if="open" class="app-top-bar-user-menu" role="menu">
          <button
            type="button"
            role="menuitem"
            class="app-top-bar-user-menu-item"
            @click.stop="onSignOut"
          >
            Sign out
          </button>
        </div>
      </div>
    </div>
  </header>
</template>
