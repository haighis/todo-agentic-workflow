<script setup lang="ts">
import { RouterView } from 'vue-router'

import DevDiagnosticsPanel from './components/dev/DevDiagnosticsPanel.vue'

const showDevTools = import.meta.env.DEV
</script>

<template>
  <RouterView />
  <DevDiagnosticsPanel v-if="showDevTools" />
</template>
