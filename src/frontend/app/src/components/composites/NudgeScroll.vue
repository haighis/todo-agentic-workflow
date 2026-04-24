<!--
  Horizontal scroller wrapper for NudgeCard. Port of .nudge-section /
  .nudge-scroll from src/frontend/styles/app.css:593–622.
-->
<script setup lang="ts">
defineProps<{
  title?: string
}>()
</script>

<template>
  <section class="nudge-section">
    <div v-if="title || $slots.title" class="nudge-section-h">
      <h4>
        <slot name="title">{{ title }}</slot>
      </h4>
    </div>
    <div class="nudge-scroll thin-scroll">
      <slot />
    </div>
  </section>
</template>
