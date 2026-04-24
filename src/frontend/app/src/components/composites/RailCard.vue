<!--
  Port of .rail-card from src/frontend/styles/app.css:878–904.
-->
<script setup lang="ts">
defineProps<{
  tinted?: boolean
}>()
</script>

<template>
  <div :class="['rail-card', tinted ? 'rail-card--tinted' : null]">
    <div v-if="$slots.title" class="rail-card-title">
      <slot name="title" />
    </div>
    <div v-if="$slots.body" class="rail-card-body">
      <slot name="body" />
    </div>
    <slot />
  </div>
</template>
