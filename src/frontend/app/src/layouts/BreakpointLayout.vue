<!--
  BreakpointLayout — top-level responsive chooser (plan-008 Phase 4 / T5).
  Uses @vueuse/core's useMediaQuery so the shell swap is reactive on
  resize. Threshold 900px matches ADR-008's desktop breakpoint.
-->
<script setup lang="ts">
import { useMediaQuery } from '@vueuse/core'
import MobileAppShell from '../components/shells/MobileAppShell.vue'
import DesktopAppShell from '../components/shells/DesktopAppShell.vue'

const isDesktop = useMediaQuery('(min-width: 900px)')
</script>

<template>
  <DesktopAppShell v-if="isDesktop" />
  <MobileAppShell v-else />
</template>
