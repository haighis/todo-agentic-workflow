<!--
  AppSidebar — desktop sidebar shell (plan-008 Phase 4).
  Renders brand header + Lists + Goals sections with inline "Add"
  affordances at the bottom of each. Every row is a <RouterLink>
  wrapping a <SidebarListItem>/<SidebarGoalItem>; the active class is
  derived from the current route — `useRoute()` reacts to navigations.
  Prototype reference: components/desktop.jsx:17–70.
-->
<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink, useRoute } from 'vue-router'

import AppMark from '../primitives/AppMark.vue'
import SidebarListItem from '../primitives/SidebarListItem.vue'
import SidebarGoalItem from '../primitives/SidebarGoalItem.vue'
import AddListInline from '../primitives/AddListInline.vue'
import IconInbox from '../icons/IconInbox.vue'
import IconCalendar from '../icons/IconCalendar.vue'
import IconRefresh from '../icons/IconRefresh.vue'
import IconList from '../icons/IconList.vue'
import IconSettings from '../icons/IconSettings.vue'
import IconBell from '../icons/IconBell.vue'

import { useListsStore } from '../../stores/lists'
import { useGoalsStore } from '../../stores/goals'
import type { Goal, TodoList } from '../../api/types'

import './AppSidebar.css'

const route = useRoute()
const listsStore = useListsStore()
const listsQuery = listsStore.useListsQuery()
const goalsStore = useGoalsStore()
const goalsQuery = goalsStore.useGoalsQuery()

// Hard-coded primary navigation — these routes are always present in the
// router regardless of the user's data.
const primaryItems = [
  { to: '/today', name: 'today', label: 'Today', icon: IconCalendar },
  { to: '/review', name: 'review', label: 'Review', icon: IconRefresh },
  { to: '/reach', name: 'reach', label: 'Reach', icon: IconInbox },
]

const lists = computed<TodoList[]>(() => listsQuery.data.value ?? [])

const goals = computed<Goal[]>(() => goalsQuery.data.value ?? [])

function isListActive(listId: string): boolean {
  const n = route.name
  return (n === 'list' || n === 'list-todo') && route.params.listId === listId
}

function isGoalActive(id: string): boolean {
  return route.name === 'goal' && route.params.goalId === id
}

function onCreateList(name: string): void {
  listsStore.create.mutate({ name })
}

function onCreateGoal(name: string): void {
  goalsStore.create.mutate({ title: name })
}
</script>

<template>
  <div class="desk-side-inner">
    <div class="desk-side-brand">
      <AppMark size="md" />
      <span class="desk-side-brand-name">Violet</span>
    </div>

    <div class="desk-side-group-label">Navigate</div>
    <RouterLink
      v-for="item in primaryItems"
      :key="item.to"
      v-slot="{ isActive, navigate }"
      :to="item.to"
      custom
    >
      <SidebarListItem :label="item.label" :active="isActive" @click="navigate">
        <template #icon>
          <component :is="item.icon" :size="14" />
        </template>
      </SidebarListItem>
    </RouterLink>

    <div class="desk-side-group-label">Lists</div>
    <RouterLink
      v-slot="{ navigate }"
      to="/lists/inbox"
      custom
    >
      <SidebarListItem label="Inbox" :active="isListActive('inbox')" @click="navigate">
        <template #icon>
          <IconInbox :size="14" />
        </template>
      </SidebarListItem>
    </RouterLink>
    <div v-if="lists.length === 0 && !listsQuery.isLoading.value" class="app-sidebar-empty">
      No lists yet.
    </div>
    <RouterLink
      v-for="list in lists"
      :key="list.id"
      v-slot="{ navigate }"
      :to="`/lists/${list.id}`"
      custom
    >
      <SidebarListItem :label="list.name" :active="isListActive(list.id)" @click="navigate">
        <template #icon>
          <IconList :size="14" />
        </template>
      </SidebarListItem>
    </RouterLink>
    <AddListInline placeholder="Add list…" aria-label="Add list" @create="onCreateList" />

    <div class="desk-side-group-label">Goals</div>
    <RouterLink
      v-for="g in goals"
      :key="g.id"
      v-slot="{ navigate }"
      :to="`/goals/${g.id}`"
      custom
    >
      <SidebarGoalItem :label="g.title" :active="isGoalActive(g.id)" @click="navigate" />
    </RouterLink>
    <AddListInline placeholder="Add goal…" aria-label="Add goal" @create="onCreateGoal" />

    <div class="desk-side-group-label">Settings</div>
    <RouterLink
      v-slot="{ navigate }"
      to="/settings/profile"
      custom
    >
      <SidebarListItem
        label="Profile"
        :active="route.name === 'settings-profile'"
        @click="navigate"
      >
        <template #icon>
          <IconSettings :size="14" />
        </template>
      </SidebarListItem>
    </RouterLink>
    <RouterLink
      v-slot="{ navigate }"
      to="/settings/notifications"
      custom
    >
      <SidebarListItem
        label="Notifications"
        :active="route.name === 'settings-notifications' || route.name === 'reach'"
        @click="navigate"
      >
        <template #icon>
          <IconBell :size="14" />
        </template>
      </SidebarListItem>
    </RouterLink>
  </div>
</template>
