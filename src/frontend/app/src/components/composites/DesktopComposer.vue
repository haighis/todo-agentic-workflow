<!--
  Port of .desk-composer from src/frontend/styles/app.css:790–838.
  Textarea auto-grows from min-height 24px up to max-height 120px;
  overflow falls back to scroll once the cap is hit.
-->
<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'

import { FIELD_MAX_LENGTH } from '../../config/fieldMaxLengths'

const model = defineModel<string>({ default: '' })

const emit = defineEmits<{
  submit: [value: string]
}>()

const textareaRef = ref<HTMLTextAreaElement | null>(null)

function autoGrow() {
  const el = textareaRef.value
  if (!el) return
  el.style.height = 'auto'
  // Cap at 120px so styles + layout stay predictable; CSS max-height
  // will clip if the assignment overshoots via fractional pixels.
  el.style.height = `${Math.min(el.scrollHeight, 120)}px`
}

watch(model, () => {
  // Measure after the new value lands in the DOM.
  void nextTick(autoGrow)
})

function onKeydown(ev: KeyboardEvent) {
  // Enter (no shift) sends; Shift+Enter inserts a newline.
  if (ev.key === 'Enter' && !ev.shiftKey) {
    ev.preventDefault()
    emit('submit', model.value)
  }
}
</script>

<template>
  <div class="desk-composer">
    <div class="desk-composer-inner">
      <textarea
        ref="textareaRef"
        v-model="model"
        class="desk-composer-input"
        rows="1"
        :maxlength="FIELD_MAX_LENGTH.chatComposer"
        :placeholder="
          ($attrs.placeholder as string | undefined) ??
          'Say anything — add a task, ask what’s next…'
        "
        @input="autoGrow"
        @keydown="onKeydown"
      />
      <div class="desk-composer-row">
        <div class="desk-composer-hint">
          <slot name="hint" />
        </div>
        <div class="desk-composer-actions">
          <slot name="actions" />
        </div>
      </div>
    </div>
  </div>
</template>
