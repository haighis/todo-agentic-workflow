<!--
  OneTapPrompts — row of suggestion chips shown when a conversation has
  zero user messages (plan-008 Phase 4). Clicking a chip emits `pick`
  with the prefilled message text.
-->
<script setup lang="ts">
import SuggestChip from '../primitives/SuggestChip.vue'

defineProps<{
  /** Hide the row once the user has sent at least one message. */
  hasUserMessage: boolean
}>()

const emit = defineEmits<{
  pick: [text: string]
}>()

const prompts = ["What's due today?", 'Plan my week', 'What keeps slipping?', 'Clear my plate']

function onPick(text: string): void {
  emit('pick', text)
}
</script>

<template>
  <ul v-if="!hasUserMessage" class="one-tap-prompts">
    <li v-for="text in prompts" :key="text" class="one-tap-prompts__item">
      <SuggestChip @click="onPick(text)">
        {{ text }}
      </SuggestChip>
    </li>
  </ul>
</template>

<style scoped>
.one-tap-prompts {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  padding: 12px 0;
  margin: 0;
  list-style: none;
}

</style>
