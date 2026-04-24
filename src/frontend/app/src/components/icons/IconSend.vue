<script setup lang="ts">
import Icon from './Icon.vue'
defineProps<{ size?: number }>()
</script>

<template>
  <Icon :size="size">
    <path d="M4 12l16-8-6 18-3-8-7-2z" />
  </Icon>
</template>
