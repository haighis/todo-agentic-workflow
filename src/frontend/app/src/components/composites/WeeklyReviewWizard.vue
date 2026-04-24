<!--
  Multi-step weekly review flow (plan-008 T39). Persists step + drafts in
  sessionStorage via VueUse so refreshes resume. Final step creates the
  WeeklyReview conversation then navigates to /today.
-->
<script setup lang="ts">
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import { useSessionStorage } from '@vueuse/core'
import { useMutation, useQueryClient } from '@tanstack/vue-query'

import Button from '../primitives/Button.vue'
import Pill from '../primitives/Pill.vue'

import endpoints from '../../api/endpoints'
import { useTodosStore } from '../../stores/todos'
import { useToast } from '../../composables/useToast'

const SUMMARIES_KEY = ['conversations', 'summaries', 'review'] as const

const router = useRouter()
const queryClient = useQueryClient()
const toast = useToast()
const todos = useTodosStore()

const step = useSessionStorage('violet-wr-wizard-step', 1)
const winsDraft = useSessionStorage('violet-wr-wizard-wins', '')
const overdueAck = useSessionStorage('violet-wr-wizard-overdue-ack', false)
const intentionsDraft = useSessionStorage('violet-wr-wizard-intentions', '')

const overdueQuery = todos.useTodosQuery(
  computed(() => ({ status: 'Active', dueOn: 'Overdue' as const })),
)

const overdueCount = computed(() => overdueQuery.data.value?.length ?? 0)

const totalSteps = 3

const generate = useMutation({
  mutationFn: () => endpoints.conversations.create({ type: 'WeeklyReview' }),
  onSuccess: async () => {
    step.value = 1
    winsDraft.value = ''
    overdueAck.value = false
    intentionsDraft.value = ''
    await queryClient.invalidateQueries({ queryKey: SUMMARIES_KEY })
    toast.show({ message: 'Weekly review saved.', variant: 'success' })
    await router.push('/today')
  },
  onError: (err: Error) => {
    toast.show({ message: err.message || 'Could not create review.', variant: 'danger' })
  },
})

function next(): void {
  if (step.value < totalSteps) {
    step.value += 1
    return
  }
  generate.mutate()
}

function back(): void {
  if (step.value > 1) step.value -= 1
}

const canProceed = computed(() => {
  if (step.value === 1) return winsDraft.value.trim().length > 0
  if (step.value === 2) return overdueAck.value || overdueCount.value === 0
  if (step.value === 3) return intentionsDraft.value.trim().length > 0
  return false
})

const isLastStep = computed(() => step.value === totalSteps)

function onKey(ev: KeyboardEvent): void {
  if (ev.key === 'Escape') back()
}
</script>

<template>
  <section
    class="wr-wizard"
    role="region"
    aria-labelledby="wr-wizard-title"
    @keydown="onKey"
  >
    <header class="wr-wizard-head">
      <p class="wr-wizard-eyebrow">Weekly review</p>
      <h1 id="wr-wizard-title" class="wr-wizard-title">Walk through your week</h1>
      <p class="wr-wizard-sub">
        Three short steps — your answers stay in this browser tab until you finish (session only).
      </p>
      <div class="wr-progress" aria-hidden="true">
        <span
          v-for="s in totalSteps"
          :key="s"
          :class="['wr-dot', s <= step ? 'wr-dot--on' : null]"
        />
      </div>
      <p class="wr-step-label" aria-live="polite">
        Step {{ step }} of {{ totalSteps }}
      </p>
    </header>

    <div v-if="step === 1" class="wr-panel">
      <label class="wr-field">
        <span class="wr-label">What went well? (wins)</span>
        <textarea
          v-model="winsDraft"
          class="wr-textarea"
          rows="5"
          placeholder="Capture a few wins — big or small."
          aria-required="true"
        />
      </label>
    </div>

    <div v-else-if="step === 2" class="wr-panel">
      <p class="wr-copy">
        You have <strong>{{ overdueCount }}</strong> overdue task(s).
      </p>
      <label class="wr-check">
        <input v-model="overdueAck" type="checkbox" />
        <span>I've looked at what's overdue and know what I'm carrying forward.</span>
      </label>
      <p v-if="overdueQuery.isPending.value" class="wr-muted">Loading overdue…</p>
      <Pill v-else-if="overdueQuery.isError.value" variant="danger">Couldn't load overdue count.</Pill>
    </div>

    <div v-else class="wr-panel">
      <label class="wr-field">
        <span class="wr-label">Intentions for next week</span>
        <textarea
          v-model="intentionsDraft"
          class="wr-textarea"
          rows="5"
          placeholder="What do you want to focus on next?"
          aria-required="true"
        />
      </label>
    </div>

    <footer class="wr-actions">
      <Button variant="ghost" type="button" :disabled="step <= 1 || generate.isPending.value" @click="back">
        Back
      </Button>
      <Button
        variant="primary"
        type="button"
        :disabled="!canProceed || generate.isPending.value"
        @click="next"
      >
        {{
          generate.isPending.value
            ? 'Saving…'
            : isLastStep
              ? 'Finish & generate review'
              : 'Next'
        }}
      </Button>
    </footer>
  </section>
</template>

<style scoped>
.wr-wizard {
  display: flex;
  flex-direction: column;
  gap: 20px;
  padding: 8px 2px 32px;
}

.wr-wizard-head {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.wr-wizard-eyebrow {
  margin: 0;
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.12em;
  text-transform: uppercase;
  color: var(--clay-500);
}

.wr-wizard-title {
  margin: 0;
  font-family: var(--font-display);
  font-size: 26px;
  font-weight: 500;
  color: var(--ink-deep);
}

.wr-wizard-sub {
  margin: 0;
  font-family: var(--font-body);
  font-size: 14px;
  color: var(--clay-500);
  max-width: 52ch;
}

.wr-progress {
  display: flex;
  gap: 8px;
  margin-top: 8px;
}

.wr-dot {
  width: 10px;
  height: 10px;
  border-radius: 999px;
  background: var(--stone);
}

.wr-dot--on {
  background: var(--violet-600);
}

.wr-step-label {
  margin: 0;
  font-size: 13px;
  color: var(--clay-500);
}

.wr-panel {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.wr-field {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.wr-label {
  font-size: 13px;
  font-weight: 600;
  color: var(--ink-deep);
}

.wr-textarea {
  font-family: var(--font-body);
  font-size: 15px;
  padding: 12px 14px;
  border-radius: 12px;
  border: 1px solid var(--stone);
  background: var(--linen);
  color: var(--ink);
  resize: vertical;
  min-height: 120px;
}

.wr-copy {
  margin: 0;
  font-family: var(--font-body);
  font-size: 15px;
  color: var(--ink);
}

.wr-check {
  display: flex;
  gap: 10px;
  align-items: flex-start;
  font-family: var(--font-body);
  font-size: 14px;
  color: var(--ink);
}

.wr-muted {
  margin: 0;
  font-size: 13px;
  color: var(--clay-500);
}

.wr-actions {
  display: flex;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}
</style>
