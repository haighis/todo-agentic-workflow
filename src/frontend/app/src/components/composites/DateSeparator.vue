<!--
  Port of .date-sep from src/frontend/styles/app.css:264–272.
  Matches the "— {label} —" shape in chat.jsx DateSep.
-->
<script setup lang="ts">
defineProps<{ label: string }>()
</script>

<template>
  <div class="date-sep">— {{ label }} —</div>
</template>
