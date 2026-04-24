// Vue Router configuration (plan-008 Phase 2 / T17; Phase 4 T9 wraps
// authenticated routes in the BreakpointLayout).
//
// The full route table from ADR-008 is wired here. Public routes
// (`/login`, `/auth/complete-profile`, `/_/showcase`) stay outside the
// breakpoint layout so they render their own full-bleed surface. Every
// authed route lives as a child of `/` under BreakpointLayout; each
// child carries `meta.title` for the top-bar binding.

import {
  createRouter,
  createWebHistory,
  type NavigationGuardWithThis,
  type RouteLocationNormalized,
  type RouteRecordRaw,
} from 'vue-router'

import { ApiError } from '../api/client'
import endpoints from '../api/endpoints'

import BreakpointLayout from '../layouts/BreakpointLayout.vue'
import HomeView from '../views/HomeView.vue'
import TodayView from '../views/TodayView.vue'
import ListView from '../views/ListView.vue'
import ReviewView from '../views/ReviewView.vue'
import ReachView from '../views/ReachView.vue'
import GoalView from '../views/GoalView.vue'
import LoginView from '../views/LoginView.vue'
import CompleteProfileView from '../views/CompleteProfileView.vue'
import ProfileView from '../views/ProfileView.vue'
import OAuthErrorView from '../views/OAuthErrorView.vue'
import NotFoundView from '../views/NotFoundView.vue'

const PUBLIC_ROUTE_NAMES = new Set<string>([
  'login',
  'login-error',
  'complete-profile',
  'home-legacy',
  'not-found',
])

const routes: RouteRecordRaw[] = [
  // Sprint 0 dev landing — kept under `/dev/home` for the smoke test.
  {
    path: '/dev/home',
    name: 'home-legacy',
    component: HomeView,
    meta: { public: true },
  },
  {
    path: '/',
    component: BreakpointLayout,
    children: [
      { path: '', redirect: '/today' },
      { path: 'today', name: 'today', component: TodayView, meta: { title: 'Today' } },
      {
        path: 'lists/:listId/todos/:todoId',
        name: 'list-todo',
        component: ListView,
        props: true,
        meta: { title: 'List' },
      },
      {
        path: 'lists/:listId',
        name: 'list',
        component: ListView,
        props: true,
        meta: { title: 'List' },
      },
      {
        path: 'goals/:goalId',
        name: 'goal',
        component: GoalView,
        props: true,
        meta: { title: 'Goal' },
      },
      { path: 'review', name: 'review', component: ReviewView, meta: { title: 'Review' } },
      { path: 'reach', name: 'reach', component: ReachView, meta: { title: 'Reach' } },
      {
        path: 'settings/notifications',
        name: 'settings-notifications',
        component: ReachView,
        meta: { title: 'Reach' },
      },
      {
        path: 'settings/profile',
        name: 'settings-profile',
        component: ProfileView,
        meta: { title: 'Profile' },
      },
      // Mobile-only chat surface; desktop keeps chat in the right rail,
      // so a desktop visitor hitting /chat gets redirected to /today.
      {
        path: 'chat',
        name: 'chat',
        meta: { title: 'Chat' },
        component: () => import('../components/chat/ChatSurface.vue'),
        beforeEnter: () => {
          if (typeof window !== 'undefined' && window.matchMedia('(min-width: 900px)').matches) {
            return { name: 'today' }
          }
          return true
        },
      },
      {
        path: ':pathMatch(.*)*',
        name: 'not-found',
        component: NotFoundView,
        meta: { title: 'Not found', public: true },
      },
    ],
  },
  {
    path: '/login',
    name: 'login',
    component: LoginView,
    meta: { public: true },
  },
  {
    path: '/login/error',
    name: 'login-error',
    component: OAuthErrorView,
    meta: { public: true },
  },
  {
    path: '/auth/complete-profile',
    name: 'complete-profile',
    component: CompleteProfileView,
    meta: { public: true },
  },
]

// Dev-only showcase route (plan-004 T36). Mirrors the T35 TweaksPanel gate
// so it tree-shakes out of production builds.
if (import.meta.env.DEV || import.meta.env.VITE_SHOW_TWEAKS === '1') {
  routes.push({
    path: '/_/showcase',
    name: 'showcase',
    component: () => import('../views/ShowcaseView.vue'),
    meta: { public: true },
  })
  PUBLIC_ROUTE_NAMES.add('showcase')
}

export const router = createRouter({
  history: createWebHistory(),
  routes,
})

function isPublic(to: RouteLocationNormalized): boolean {
  if (to.meta?.public === true) return true
  const name = typeof to.name === 'string' ? to.name : ''
  return PUBLIC_ROUTE_NAMES.has(name)
}

const authGuard: NavigationGuardWithThis<undefined> = async (to) => {
  if (isPublic(to)) return true

  // Skip the network call in unit/test environments that don't hand us a
  // server. Tests can opt in to the guard by stubbing whoami via msw.
  if (typeof window === 'undefined') return true

  try {
    await endpoints.auth.whoami()
    return true
  } catch (err) {
    // 401 is the expected anonymous path — fall through to the redirect.
    // Any other error: also redirect to login so the user has a way out.
    if (!(err instanceof ApiError)) {
      // Network failure: send to login rather than crashing the SPA.
    }
  }

  return {
    name: 'login',
    query: { returnUrl: to.fullPath },
  }
}

router.beforeEach(authGuard)

export default router
