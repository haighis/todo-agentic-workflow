<!--
  ReviewView — /review (plan-008 Phase 5). Lists conversations, picks the
  latest WeeklyReview summary row, loads full conversation detail for stats.
-->
<script setup lang="ts">
import { computed } from 'vue'
import { useQuery, useQueryClient } from '@tanstack/vue-query'

import ReviewScreen from '../components/composites/ReviewScreen.vue'
import WeeklyReviewWizard from '../components/composites/WeeklyReviewWizard.vue'
import Button from '../components/primitives/Button.vue'
import Pill from '../components/primitives/Pill.vue'
import Skeleton from '../components/primitives/Skeleton.vue'

import endpoints from '../api/endpoints'
import type { Conversation, ConversationType } from '../api/types'
function isWeeklyReviewType(t: ConversationType | number): boolean {
  return t === 'WeeklyReview' || t === 1
}

const queryClient = useQueryClient()

const SUMMARIES_KEY = ['conversations', 'summaries', 'review'] as const

const summariesQuery = useQuery({
  queryKey: SUMMARIES_KEY,
  queryFn: () => endpoints.conversations.list({ pageSize: 50 }),
})

const weeklyReviewId = computed(() => {
  const rows = summariesQuery.data.value ?? []
  const hit = rows.find((c) => isWeeklyReviewType(c.type))
  return hit?.id ?? null
})

const detailQuery = useQuery({
  queryKey: computed(() => ['conversations', 'detail', weeklyReviewId.value]),
  queryFn: () =>
    endpoints.conversations.get({ conversationId: weeklyReviewId.value! }),
  enabled: computed(() => !!weeklyReviewId.value),
})

const latest = computed<Conversation | null>(() => detailQuery.data.value ?? null)

const stats = computed(() => {
  const s = latest.value?.summary ?? null
  return {
    wins: s?.wins ?? [],
    overdue: s?.overdueCount ?? 0,
    deferred: s?.deferredCount ?? 0,
    completed: s?.completedCount ?? 0,
  }
})

const pageLoading = computed(
  () =>
    summariesQuery.isPending.value ||
    (weeklyReviewId.value !== null && detailQuery.isPending.value),
)
</script>

<template>
  <main id="main" class="review-view">
    <div v-if="summariesQuery.isPending.value" class="review-loading">
      <Skeleton width="36%" />
      <Skeleton width="82%" height="28px" />
      <Skeleton width="62%" />
    </div>

    <div v-else-if="summariesQuery.isError.value" class="review-error">
      <Pill variant="danger">{{ summariesQuery.error.value?.message ?? "Couldn't load review." }}</Pill>
      <Button variant="primary" @click="() => queryClient.invalidateQueries({ queryKey: SUMMARIES_KEY })">
        Retry
      </Button>
    </div>

    <WeeklyReviewWizard v-else-if="!weeklyReviewId" />

    <template v-else>
      <div v-if="pageLoading" class="review-loading">
        <Skeleton width="36%" />
        <Skeleton width="82%" height="28px" />
        <Skeleton width="62%" />
      </div>

      <div v-else-if="detailQuery.isError.value" class="review-error">
        <Pill variant="danger">{{ detailQuery.error.value?.message ?? "Couldn't load review detail." }}</Pill>
        <Button
          variant="primary"
          @click="() => queryClient.invalidateQueries({ queryKey: ['conversations', 'detail', weeklyReviewId] })"
        >
          Retry
        </Button>
      </div>

      <ReviewScreen v-else-if="latest">
        <template #eyebrow>Weekly review</template>
        <template #title>
          {{ latest.summary?.title ?? 'Your week' }}
        </template>
        <template v-if="stats.wins.length > 0" #quote>
          {{ stats.wins[0] }}
        </template>
        <template #stats>
          <div class="review-stats-row">
            <div class="review-stat">
              <div class="review-stat-value">{{ stats.completed }}</div>
              <div class="review-stat-label">Completed</div>
            </div>
            <div class="review-stat">
              <div class="review-stat-value">{{ stats.overdue }}</div>
              <div class="review-stat-label">Overdue</div>
            </div>
            <div class="review-stat">
              <div class="review-stat-value">{{ stats.deferred }}</div>
              <div class="review-stat-label">Deferred</div>
            </div>
          </div>
        </template>
        <template v-if="stats.wins.length > 1" #questions>
          <h3 class="review-wins-heading">Wins</h3>
          <ul class="review-wins-list">
            <li v-for="(w, i) in stats.wins" :key="i">{{ w }}</li>
          </ul>
        </template>
        <template #footer>
          <div class="review-footer-actions">
            <Button variant="ghost" @click="() => queryClient.invalidateQueries({ queryKey: SUMMARIES_KEY })">
              Refresh
            </Button>
          </div>
        </template>
      </ReviewScreen>
    </template>
  </main>
</template>

<style scoped>
.review-view {
  max-width: 760px;
  margin: 0 auto;
  height: 100%;
}

.review-loading,
.review-error {
  display: flex;
  flex-direction: column;
  gap: 16px;
  padding: 40px 22px;
  align-items: flex-start;
}

.review-stats-row {
  display: flex;
  gap: 24px;
}

.review-stat-value {
  font-family: var(--font-display);
  font-size: 28px;
  font-weight: 500;
  color: var(--ink-deep);
}

.review-stat-label {
  font-family: var(--font-body);
  font-size: 11px;
  text-transform: uppercase;
  letter-spacing: 0.1em;
  color: var(--clay-300);
}

.review-wins-heading {
  font-family: var(--font-display);
  font-size: 18px;
  color: var(--ink-deep);
  margin: 0 0 6px;
}

.review-wins-list {
  margin: 0;
  padding-left: 18px;
  color: var(--clay-500);
  font-family: var(--font-body);
  line-height: 1.6;
}
</style>
