<!--
  MessageRole — typographic eyebrow for chat messages (plan-008 Phase 3).
  Reuses the `.bubble-agent-name` class so the uppercase small-caps
  treatment stays consistent with the prototype.
-->
<script setup lang="ts">
import { computed } from 'vue'

const props = defineProps<{
  role: 'user' | 'assistant'
}>()

const label = computed(() => (props.role === 'user' ? 'You' : 'Violet'))
</script>

<template>
  <div :class="['bubble-agent-name', `bubble-agent-name--${role}`]">{{ label }}</div>
</template>
