<!--
  Port of .nudge-card from src/frontend/styles/app.css:623–681.
  Slots mirror the label → title → body → foot rhythm in chat.jsx
  NudgeSection, and the `tinted` prop flips to the accent-soft variant.
  The card's title renders as <h4> per ADR-004 §5 semantic-HTML rule.
-->
<script setup lang="ts">
defineProps<{
  tinted?: boolean
}>()
</script>

<template>
  <article :class="['nudge-card', tinted ? 'nudge-card--tinted' : null]">
    <div v-if="$slots.label" class="nudge-card-label">
      <slot name="label" />
    </div>
    <h4 v-if="$slots.title" class="nudge-card-title">
      <slot name="title" />
    </h4>
    <div v-if="$slots.body" class="nudge-card-body">
      <slot name="body" />
    </div>
    <div v-if="$slots.foot" class="nudge-card-foot">
      <slot name="foot" />
    </div>
  </article>
</template>
