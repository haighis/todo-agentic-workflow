<!--
  Port of .suggest-chip from src/frontend/styles/app.css:449–467.
-->
<script setup lang="ts">
defineEmits<{
  click: [ev: MouseEvent]
}>()
</script>

<template>
  <button type="button" class="suggest-chip" @click="(ev) => $emit('click', ev)">
    <slot name="icon" />
    <slot />
  </button>
</template>
