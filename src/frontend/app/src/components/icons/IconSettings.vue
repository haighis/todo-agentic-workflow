<script setup lang="ts">
import Icon from './Icon.vue'
defineProps<{ size?: number }>()
</script>

<template>
  <Icon :size="size">
    <circle cx="12" cy="12" r="3" />
    <path
      d="M19 12a7 7 0 0 0-.1-1.2l2-1.6-2-3.4-2.4.9a7 7 0 0 0-2-1.2L14 3h-4l-.5 2.5a7 7 0 0 0-2 1.2L5 5.8 3 9.2l2 1.6A7 7 0 0 0 5 12c0 .4 0 .8.1 1.2l-2 1.6 2 3.4 2.4-.9a7 7 0 0 0 2 1.2L10 21h4l.5-2.5a7 7 0 0 0 2-1.2l2.5.9 2-3.4-2-1.6c.1-.4.1-.8.1-1.2z"
    />
  </Icon>
</template>
