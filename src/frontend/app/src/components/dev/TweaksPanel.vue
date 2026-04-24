<!--
  Port of .tweaks / .tweaks-h* / .tweaks-row / .tweaks-label /
  .tweaks-opts / .tweaks-opt{.active} / .tweaks-swatches /
  .tweaks-sw{.active} from src/frontend/styles/app.css:1109–1178.

  Runtime accent + bubble toggle. Mounts only when running in dev mode
  (`import.meta.env.DEV`) or when the `VITE_SHOW_TWEAKS=1` env flag is
  set. Callers should guard with `v-if="shouldShow"` on the exported
  sibling constant so the panel tree-shakes out of production bundles.
-->
<script lang="ts">
/**
 * Top-level named export: parents can import `{ shouldShow }` and
 * guard the mount without instantiating the component.
 */
export const shouldShow: boolean = import.meta.env.DEV || import.meta.env.VITE_SHOW_TWEAKS === '1'

const ACCENT_SWATCH: Record<string, string> = {
  violet: 'oklch(48% 0.09 310deg)',
  clay: 'oklch(62% 0.11 40deg)',
  moss: 'oklch(55% 0.065 140deg)',
  wheat: 'oklch(78% 0.095 85deg)',
}

export function accentSwatch(name: string): string {
  return ACCENT_SWATCH[name] ?? ACCENT_SWATCH.violet
}
</script>

<script setup lang="ts">
import { ref } from 'vue'
import {
  usePreferences,
  ACCENTS,
  BUBBLES,
  type Accent,
  type Bubble,
} from '../../composables/usePreferences'

const { accent, bubble } = usePreferences()
const open = ref(true)

function selectAccent(next: Accent) {
  accent.value = next
}

function selectBubble(next: Bubble) {
  bubble.value = next
}
</script>

<template>
  <aside :class="['tweaks', open ? 'open' : null]" aria-label="Design tweaks">
    <div class="tweaks-h">
      <div class="tweaks-h-title">Tweaks</div>
      <button
        type="button"
        class="icon-btn"
        :aria-label="open ? 'Hide tweaks' : 'Show tweaks'"
        :aria-expanded="open ? 'true' : 'false'"
        @click="open = !open"
      >
        {{ open ? '–' : '+' }}
      </button>
    </div>

    <div class="tweaks-row">
      <div class="tweaks-label">Accent</div>
      <div class="tweaks-swatches">
        <button
          v-for="option in ACCENTS"
          :key="option"
          type="button"
          :class="['tweaks-sw', accent === option ? 'active' : null]"
          :style="{ background: accentSwatch(option) }"
          :aria-label="`Accent ${option}`"
          :aria-pressed="accent === option ? 'true' : 'false'"
          @click="selectAccent(option)"
        />
      </div>
    </div>

    <div class="tweaks-row">
      <div class="tweaks-label">Bubble</div>
      <div class="tweaks-opts">
        <button
          v-for="option in BUBBLES"
          :key="option"
          type="button"
          :class="['tweaks-opt', bubble === option ? 'active' : null]"
          :aria-pressed="bubble === option ? 'true' : 'false'"
          @click="selectBubble(option)"
        >
          {{ option }}
        </button>
      </div>
    </div>
  </aside>
</template>
