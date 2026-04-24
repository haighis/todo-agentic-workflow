<!--
  DesktopAppShell — three-column desktop shell (plan-008 Phase 4 / T4).
  sidebar = AppSidebar (lists/goals/nav)
  main    = <RouterView /> + AppTopBar as its header
  rail    = ChatDock
-->
<script setup lang="ts">
import { computed } from 'vue'
import { RouterView, useRoute } from 'vue-router'

import DesktopShell from './DesktopShell.vue'
import DesktopRail from '../composites/DesktopRail.vue'
import AppSidebar from './AppSidebar.vue'
import AppTopBar from './AppTopBar.vue'
import ChatDock from '../chat/ChatDock.vue'

const route = useRoute()
const title = computed(() => (route.meta?.title as string | undefined) ?? 'Violet')
</script>

<template>
  <DesktopShell>
    <template #sidebar>
      <AppSidebar />
    </template>
    <template #main>
      <AppTopBar>
        <template #title>{{ title }}</template>
      </AppTopBar>
      <div class="desk-main-body thin-scroll">
        <RouterView />
      </div>
    </template>
    <template #rail>
      <DesktopRail>
        <ChatDock />
      </DesktopRail>
    </template>
  </DesktopShell>
</template>
