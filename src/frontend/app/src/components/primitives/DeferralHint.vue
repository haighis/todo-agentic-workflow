<!--
  DeferralHint — small italic caption under a todo when it has been
  deferred at least once. Renders nothing for count <= 0 so callers
  don't have to gate the component themselves.
-->
<script setup lang="ts">
import './DeferralHint.css'

const props = defineProps<{
  deferralCount: number
}>()

const visible = props.deferralCount > 0
</script>

<template>
  <span v-if="visible" class="deferral-hint">
    You've deferred this {{ deferralCount }} time{{ deferralCount === 1 ? '' : 's' }}.
  </span>
</template>
