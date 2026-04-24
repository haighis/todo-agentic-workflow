<!--
  Port of .desk / .desk-side / .desk-main / .desk-chat-scroll from
  src/frontend/styles/app.css:686–788.

  Three-column grid (240px · 1fr · 320px) with `sidebar`, `main`, and
  `rail` slots. The shell only owns the grid; content (brand,
  navigation, composer, rail cards) stays in callers so stacking order
  and data wiring remain app-level concerns.
-->
<template>
  <div class="desk">
    <!-- aria-label distinguishes complementary landmarks from .desk-rail -->
    <aside class="desk-side" aria-label="Primary navigation">
      <slot name="sidebar" />
    </aside>
    <!-- Use div (not section) so AppTopBar <header> keeps implicit banner landmark -->
    <div class="desk-main">
      <slot name="main" />
    </div>
    <slot name="rail" />
  </div>
</template>
