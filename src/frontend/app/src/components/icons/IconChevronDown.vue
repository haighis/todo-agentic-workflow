<script setup lang="ts">
import Icon from './Icon.vue'

defineProps<{ size?: number }>()
</script>

<template>
  <Icon :size="size">
    <path d="M6 9l6 6 6-6" />
  </Icon>
</template>
