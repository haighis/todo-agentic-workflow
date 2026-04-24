<!--
  Port of .composer from src/frontend/styles/app.css:470–519.
  v-model binds the text input; @submit fires when the user hits
  Enter (or clicks the send button, wired via the `leading` slot or
  a sibling button in the parent).
-->
<script setup lang="ts">
const model = defineModel<string>({ default: '' })

const emit = defineEmits<{
  submit: [value: string]
}>()

function onSubmit() {
  emit('submit', model.value)
}
</script>

<template>
  <form class="composer" @submit.prevent="onSubmit">
    <div class="composer-inner">
      <slot name="leading" />
      <input
        v-model="model"
        class="composer-input"
        type="text"
        :placeholder="($attrs.placeholder as string | undefined) ?? 'Reply, or add a task…'"
      />
      <button type="submit" class="composer-btn composer-btn--send" aria-label="Send">
        <slot name="send-icon">
          <svg aria-hidden="true" focusable="false" width="16" height="16" viewBox="0 0 16 16">
            <path
              d="M3 8h9m-3-4 4 4-4 4"
              fill="none"
              stroke="currentColor"
              stroke-width="1.8"
              stroke-linecap="round"
              stroke-linejoin="round"
            />
          </svg>
        </slot>
      </button>
    </div>
  </form>
</template>
