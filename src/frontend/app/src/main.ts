// OpenTelemetry — must load first so FetchInstrumentation wraps fetch
// before any imports below issue requests.
import './otel'

import { createApp } from 'vue'
import { createPinia } from 'pinia'
import { VueQueryPlugin } from '@tanstack/vue-query'
// Visual design tokens and base layer now owned by the production app
// (ADR-004 Phase 1). The prototype at ../../styles/ remains the visual
// reference spec — do not import from there.
import './styles/tokens.css'
import './styles/base.css'
import './styles/focus.css'
// Component stylesheets (plan-004 Phase 3 + 4). Import order after the
// focus layer so universal :focus-visible wins against any component
// selector specificity. Later phases append shells below.
import './styles/components/button.css'
import './styles/components/pill.css'
import './styles/components/suggest-chip.css'
import './styles/components/icon-button.css'
import './styles/components/kbd.css'
import './styles/components/app-mark.css'
import './styles/components/bubble-agent.css'
import './styles/components/bubble-user.css'
import './styles/components/date-separator.css'
import './styles/components/task-inline.css'
import './styles/components/task-row.css'
import './styles/components/list-view.css'
import './styles/components/composer-mobile.css'
import './styles/components/composer-desktop.css'
import './styles/components/nudge-card.css'
import './styles/components/rail-card.css'
import './styles/components/review-screen.css'
// Phase 5 shells + dev surfaces (plan-004 T32–T35).
import './styles/components/mobile-shell.css'
import './styles/components/tab-bar.css'
import './styles/components/desktop-shell.css'
import './styles/components/tweaks-panel.css'
import App from './App.vue'
import { router } from './router'
import { i18n } from './i18n'
import { usePreferences } from './composables/usePreferences'

// Initialise accent + bubble attributes before the Vue app mounts so
// the first paint already matches the user's persisted preference
// (no FOUC).
usePreferences()

const app = createApp(App)
app.use(createPinia())
app.use(router)
app.use(VueQueryPlugin)
app.use(i18n)
app.mount('#app')
