<!--
  Port of .app / .app-top / .chat-scroll from src/frontend/styles/app.css:174–261.

  Layout: vertical flex column with three zones — top strip (header),
  scroll body, tab-bar slot. All zones are slots so callers wire their
  own content; this shell only owns layout + safe-area padding.
-->
<template>
  <div class="app">
    <header class="app-top">
      <div class="app-top-left">
        <slot name="header-leading" />
        <div>
          <div v-if="$slots['header-title']" class="app-top-title">
            <slot name="header-title" />
          </div>
          <div v-if="$slots['header-sub']" class="app-top-sub">
            <slot name="header-sub" />
          </div>
        </div>
      </div>
      <div v-if="$slots['header-actions']" class="app-top-icons">
        <slot name="header-actions" />
      </div>
    </header>

    <div class="chat-scroll">
      <slot />
    </div>

    <div v-if="$slots['tab-bar']" class="app-tab-slot">
      <slot name="tab-bar" />
    </div>
  </div>
</template>
