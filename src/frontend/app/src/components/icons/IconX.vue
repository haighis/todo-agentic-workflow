<script setup lang="ts">
import Icon from './Icon.vue'
defineProps<{ size?: number }>()
</script>

<template>
  <Icon :size="size">
    <path d="M6 6l12 12M18 6l-12 12" />
  </Icon>
</template>
