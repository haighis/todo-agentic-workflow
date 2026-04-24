<script setup lang="ts">
import Icon from './Icon.vue'
defineProps<{ size?: number }>()
</script>

<template>
  <Icon :size="size">
    <path d="M4 5h16v11H9l-5 4V5z" />
  </Icon>
</template>
