<!--
  Port of .list-section-h from src/frontend/styles/app.css:554–573.
  Renders a semantic <h2> per ADR-004 §5 ("Typographic hierarchy maps
  to semantic HTML") and a count chip next to it.
-->
<script setup lang="ts">
defineProps<{
  title: string
  count: number
}>()
</script>

<template>
  <section>
    <div class="list-section-h">
      <h2>{{ title }}</h2>
      <span class="count">{{ count }} {{ count === 1 ? 'thing' : 'things' }}</span>
    </div>
    <slot />
  </section>
</template>
