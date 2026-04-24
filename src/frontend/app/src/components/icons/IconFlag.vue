<script setup lang="ts">
import Icon from './Icon.vue'
defineProps<{ size?: number }>()
</script>

<template>
  <Icon :size="size">
    <path d="M5 21V4h12l-2 4 2 4H5" />
  </Icon>
</template>
