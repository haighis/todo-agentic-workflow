<script setup lang="ts">
import Icon from './Icon.vue'
defineProps<{ size?: number }>()
</script>

<template>
  <Icon :size="size" :stroke-width="2.2">
    <path d="M5 12l4 4 10-10" />
  </Icon>
</template>
