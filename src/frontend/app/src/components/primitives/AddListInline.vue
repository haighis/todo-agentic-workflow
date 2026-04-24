<!--
  AddListInline — inline "Add list" input (plan-008 Phase 3).
  Emits `create(name)` on Enter or submit-button click; clears on success.
  The parent wires the Pinia mutation — this component is pure UI.
-->
<script setup lang="ts">
import { computed, ref } from 'vue'

import { FIELD_MAX_LENGTH } from '../../config/fieldMaxLengths'
import IconPlus from '../icons/IconPlus.vue'
import './AddListInline.css'

const props = withDefaults(
  defineProps<{
    placeholder?: string
    ariaLabel?: string
  }>(),
  { placeholder: 'Add list…', ariaLabel: 'Add list' },
)

const emit = defineEmits<{
  create: [name: string]
}>()

const value = ref('')
const canSubmit = computed(() => value.value.trim().length > 0)

function submit() {
  const name = value.value.trim()
  if (!name) return
  emit('create', name)
  value.value = ''
}

function onKeydown(ev: KeyboardEvent) {
  if (ev.key === 'Enter') {
    ev.preventDefault()
    submit()
  }
}
</script>

<template>
  <div class="add-list-inline">
    <input
      v-model="value"
      type="text"
      class="add-list-inline-input"
      :placeholder="props.placeholder"
      :aria-label="props.ariaLabel"
      :maxlength="FIELD_MAX_LENGTH.todoListName"
      @keydown="onKeydown"
    />
    <button
      type="button"
      class="add-list-inline-btn"
      :aria-label="props.ariaLabel"
      :disabled="!canSubmit"
      @click="submit"
    >
      <IconPlus :size="12" />
    </button>
  </div>
</template>
