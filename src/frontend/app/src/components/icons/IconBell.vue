<script setup lang="ts">
import Icon from './Icon.vue'
defineProps<{ size?: number }>()
</script>

<template>
  <Icon :size="size">
    <path d="M6 8a6 6 0 0 1 12 0c0 6 3 8 3 8H3s3-2 3-8M10 21a2 2 0 0 0 4 0" />
  </Icon>
</template>
