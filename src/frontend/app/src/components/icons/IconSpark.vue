<script setup lang="ts">
import Icon from './Icon.vue'
defineProps<{ size?: number }>()
</script>

<template>
  <Icon :size="size">
    <path d="M12 3l2 6 6 2-6 2-2 6-2-6-6-2 6-2z" />
  </Icon>
</template>
