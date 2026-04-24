<!--
  Port of .bubble-agent from src/frontend/styles/app.css:275–319.
  DOM shape mirrors chat.jsx MessageAgent so the three data-bubble
  treatments apply without the component having to know about them.
-->
<template>
  <div class="bubble-agent">
    <div class="bubble-agent-mark">
      <slot name="mark">V</slot>
    </div>
    <div class="bubble-agent-body">
      <div class="bubble-agent-name">
        <slot name="name">Violet</slot>
      </div>
      <div class="bubble-agent-text">
        <slot />
      </div>
    </div>
  </div>
</template>
