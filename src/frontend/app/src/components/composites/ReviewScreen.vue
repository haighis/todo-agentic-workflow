<!--
  Port of .review-screen from src/frontend/styles/app.css:1015–1104.
  Composition layout with slots for each section (eyebrow / title /
  quote / stats / questions / footer). The title renders as <h1> per
  ADR-004 §5 semantic-HTML rule.
-->
<template>
  <div class="review-screen thin-scroll">
    <header>
      <div v-if="$slots.eyebrow" class="review-eyebrow">
        <slot name="eyebrow" />
      </div>
      <h1 v-if="$slots.title" class="review-title">
        <slot name="title" />
      </h1>
    </header>

    <blockquote v-if="$slots.quote" class="review-quote">
      <slot name="quote" />
    </blockquote>

    <div v-if="$slots.stats" class="review-stats">
      <slot name="stats" />
    </div>

    <slot name="questions" />

    <slot />

    <slot name="footer" />
  </div>
</template>
