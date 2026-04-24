<!--
  MobileAppShell — mobile breakpoint shell (plan-008 Phase 4).
  Wraps MobileShell with the app-wide chrome:
    - header-leading slot: AppTopBar bound to the current route title
    - body: <RouterView />
    - tab-bar: TabBar wired to router.push()
-->
<script setup lang="ts">
import { computed, type Component } from 'vue'
import { RouterView, useRoute, useRouter } from 'vue-router'

import MobileShell from './MobileShell.vue'
import TabBar, { type TabItem } from './TabBar.vue'
import AppTopBar from './AppTopBar.vue'
import IconChat from '../icons/IconChat.vue'
import IconCalendar from '../icons/IconCalendar.vue'
import IconRefresh from '../icons/IconRefresh.vue'
import IconInbox from '../icons/IconInbox.vue'

const route = useRoute()
const router = useRouter()

const title = computed(() => (route.meta?.title as string | undefined) ?? 'Violet')

const tabs: TabItem[] = [
  { id: 'chat', label: 'Chat', icon: IconChat as unknown as Component },
  { id: 'today', label: 'Today', icon: IconCalendar as unknown as Component },
  { id: 'review', label: 'Review', icon: IconRefresh as unknown as Component },
  { id: 'reach', label: 'Reach', icon: IconInbox as unknown as Component },
]

const activeTab = computed(() => {
  const name = typeof route.name === 'string' ? route.name : ''
  return tabs.find((t) => t.id === name)?.id ?? 'today'
})

function onTabChange(id: string): void {
  void router.push({ name: id })
}
</script>

<template>
  <MobileShell>
    <template #header-leading>
      <AppTopBar>
        <template #title>{{ title }}</template>
      </AppTopBar>
    </template>
    <RouterView />
    <template #tab-bar>
      <TabBar :items="tabs" :active="activeTab" @update:active="onTabChange" />
    </template>
  </MobileShell>
</template>
