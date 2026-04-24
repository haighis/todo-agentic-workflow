<!--
  Dev-only showcase route (T36). Renders every primitive + composite +
  shell under a 4×3 matrix (accent × bubble) by cycling
  `document.body.dataset.accent` and `dataset.bubble`. Used as the
  pixel-parity surface against `src/frontend/Violet Todo.html`.
-->
<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'

import Button from '../components/primitives/Button.vue'
import Pill from '../components/primitives/Pill.vue'
import SuggestChip from '../components/primitives/SuggestChip.vue'
import IconButton from '../components/primitives/IconButton.vue'
import Kbd from '../components/primitives/Kbd.vue'
import AppMark from '../components/primitives/AppMark.vue'

import BubbleAgent from '../components/composites/BubbleAgent.vue'
import BubbleUser from '../components/composites/BubbleUser.vue'
import DateSeparator from '../components/composites/DateSeparator.vue'
import TaskInline from '../components/composites/TaskInline.vue'
import TaskRow from '../components/composites/TaskRow.vue'
import ListSection from '../components/composites/ListSection.vue'
import MobileComposer from '../components/composites/MobileComposer.vue'
import DesktopComposer from '../components/composites/DesktopComposer.vue'
import NudgeCard from '../components/composites/NudgeCard.vue'
import NudgeScroll from '../components/composites/NudgeScroll.vue'
import RailCard from '../components/composites/RailCard.vue'
import ReviewScreen from '../components/composites/ReviewScreen.vue'

import TabBar from '../components/shells/TabBar.vue'

import type { Accent, Bubble } from '../composables/usePreferences'

const ACCENTS: Accent[] = ['violet', 'clay', 'moss', 'wheat']
const BUBBLES: Bubble[] = ['editorial', 'card', 'minimal']

// Snapshot the current body attributes so we can restore them when the
// route unmounts — the showcase otherwise leaves whichever combo the
// last rendered section picked on <body>.
let originalAccent: string | undefined
let originalBubble: string | undefined

onMounted(() => {
  originalAccent = document.body.dataset.accent
  originalBubble = document.body.dataset.bubble
})

onBeforeUnmount(() => {
  if (originalAccent) document.body.dataset.accent = originalAccent
  else delete document.body.dataset.accent
  if (originalBubble) document.body.dataset.bubble = originalBubble
  else delete document.body.dataset.bubble
})

// Side-by-side prototype toggle — opens the prototype HTML in an
// iframe so humans can compare at a glance during T37.
const showPrototype = ref(false)

const tabItems = [
  { id: 'chat', label: 'Chat' },
  { id: 'tasks', label: 'Tasks' },
  { id: 'review', label: 'Review' },
]
const activeTab = ref('chat')

function setMatrix(accent: Accent, bubble: Bubble) {
  document.body.dataset.accent = accent
  document.body.dataset.bubble = bubble
}
</script>

<template>
  <main class="showcase">
    <header class="showcase-head">
      <h1>Violet showcase</h1>
      <p class="small">
        Every primitive + composite rendered under all 12 accent × bubble combos. Use against
        <code>src/frontend/Violet&nbsp;Todo.html</code> for pixel parity (T37).
      </p>
      <label class="showcase-toggle">
        <input v-model="showPrototype" type="checkbox" />
        <span>Side-by-side with prototype</span>
      </label>
    </header>

    <div :class="['showcase-layout', showPrototype ? 'with-proto' : null]">
      <div class="showcase-grid">
        <template v-for="accent in ACCENTS" :key="accent">
          <section
            v-for="bubble in BUBBLES"
            :key="`${accent}-${bubble}`"
            class="showcase-cell"
            @pointerenter="setMatrix(accent, bubble)"
            @focusin="setMatrix(accent, bubble)"
          >
            <header class="showcase-cell-head">
              <span class="eyebrow">{{ accent }} × {{ bubble }}</span>
            </header>

            <!-- Primitives -->
            <div class="showcase-block">
              <div class="showcase-label">Primitives</div>
              <div class="showcase-row">
                <Button>Primary</Button>
                <Button variant="ghost">Ghost</Button>
                <Pill>5</Pill>
                <SuggestChip>Try this</SuggestChip>
                <IconButton ariaLabel="More">.</IconButton>
                <Kbd>Enter</Kbd>
                <AppMark />
              </div>
            </div>

            <!-- Chat composites -->
            <div class="showcase-block">
              <div class="showcase-label">Chat</div>
              <DateSeparator label="Today" />
              <BubbleAgent>A gentle agent reply.</BubbleAgent>
              <BubbleUser>User response.</BubbleUser>
            </div>

            <!-- Task composites -->
            <div class="showcase-block">
              <div class="showcase-label">Tasks</div>
              <TaskInline>
                <template #title>Call plumber</template>
              </TaskInline>
              <TaskRow>
                <template #title>Send investor update</template>
                <template #meta>Deferred twice</template>
              </TaskRow>
              <ListSection title="Today" :count="3">
                <TaskRow>
                  <template #title>Example row</template>
                </TaskRow>
              </ListSection>
            </div>

            <!-- Composers -->
            <div class="showcase-block">
              <div class="showcase-label">Composers</div>
              <MobileComposer />
              <DesktopComposer />
            </div>

            <!-- Cards + rail -->
            <div class="showcase-block">
              <div class="showcase-label">Cards + rail</div>
              <NudgeScroll title="For you">
                <NudgeCard>
                  <template #label>Stale</template>
                  <template #title>Investor update</template>
                  <template #body>Deferred 3 times.</template>
                </NudgeCard>
                <NudgeCard tinted>
                  <template #label>New</template>
                  <template #title>Pick a venue</template>
                  <template #body>By Friday.</template>
                </NudgeCard>
              </NudgeScroll>
              <RailCard>
                <template #title>Focus</template>
                <template #body>3 things waiting.</template>
              </RailCard>
            </div>

            <!-- Review -->
            <div class="showcase-block">
              <div class="showcase-label">Review</div>
              <ReviewScreen>
                <template #eyebrow>Week 42</template>
                <template #title>A <em>quiet</em> week</template>
                <template #quote>Three slipped; seven shipped.</template>
              </ReviewScreen>
            </div>

            <!-- Shell navigation -->
            <div class="showcase-block">
              <div class="showcase-label">Tab bar</div>
              <TabBar
                :items="tabItems"
                :active="activeTab"
                @update:active="(id: string) => (activeTab = id)"
              />
            </div>
          </section>
        </template>
      </div>

      <!--
        Iframe src points at the prototype served from the repo root.
        For local parity walk-throughs (T37) serve `src/frontend/` via
        any static file server (e.g. `npx serve src/frontend -l 4200`)
        and point this path at that origin. Left as a relative path so
        the default behaviour degrades to a blank iframe rather than a
        hard 404 when the server isn't running.
      -->
      <iframe
        v-if="showPrototype"
        class="showcase-proto"
        src="/prototype/Violet%20Todo.html"
        title="Prototype reference"
      />
    </div>
  </main>
</template>

<style scoped>
.showcase {
  padding: 24px;
  font-family: var(--font-body);
  color: var(--ink);
  background: var(--bone);
  min-height: 100vh;
}

.showcase-head {
  margin-bottom: 24px;
}

.showcase-head h1 {
  font-family: var(--font-display);
  font-size: 32px;
  color: var(--ink-deep);
  margin-bottom: 8px;
}

.showcase-toggle {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  margin-top: 12px;
  font-size: 13px;
  color: var(--ink);
}

.showcase-layout {
  display: block;
}

.showcase-layout.with-proto {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 16px;
}

.showcase-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(320px, 1fr));
  gap: 24px;
}

.showcase-cell {
  border: 1px solid var(--border);
  border-radius: 14px;
  padding: 16px;
  background: var(--bone);
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.showcase-cell-head .eyebrow {
  font-family: var(--font-display);
  font-style: italic;
  font-size: 14px;
  color: var(--clay-500);
}

.showcase-block {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.showcase-label {
  font-size: 10.5px;
  font-weight: 600;
  letter-spacing: 0.1em;
  text-transform: uppercase;
  color: var(--clay-300);
}

.showcase-row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
}

.showcase-proto {
  width: 100%;
  height: 100vh;
  border: 1px solid var(--border);
  border-radius: 14px;
  background: var(--bone);
  position: sticky;
  top: 16px;
}
</style>
