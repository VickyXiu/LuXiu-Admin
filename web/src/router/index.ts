import { createRouter, createWebHistory, type RouterHistory } from 'vue-router'
import type { Pinia } from 'pinia'
import { legacyLink } from './legacyLinks'
import { identityPublicRoutes } from '../modules/identity/routes'
import { useSessionStore } from '../modules/identity/stores/sessionStore'
import { adminRoutes, canOpenRoute } from './adminRouteRegistry'
import { hasAccessToken } from '../utils/apiClient'

export function createRoutes(pinia: Pinia, history: RouterHistory = createWebHistory()) {
  const router = createRouter({ history, routes: [
    ...identityPublicRoutes,
    { path: '/', component: () => import('../layout/AdminLayout.vue'), children: adminRoutes },
    { path: '/:pathMatch(.*)*', name: 'missing', component: () => import('./MissingPage.vue'), meta: { public: true } },
  ] })
  const session = useSessionStore(pinia)
  const login = (next: string) => ({ path: '/login', query: { next }, replace: true })
  window.addEventListener('luxiu:expired', () => {
    session.clear()
    if (!router.currentRoute.value.meta.public) void router.replace(login(router.currentRoute.value.fullPath))
  })
  router.beforeEach(async to => {
    if (to.name === 'missing') return legacyLink(to)
    if (to.meta.public) {
      if (to.path === '/login' && hasAccessToken()) return '/home'
      return
    }
    if (!hasAccessToken()) return login(to.fullPath)
    try {
      const user = session.current ?? await session.refresh()
      if (!user) return login(to.fullPath)
      if (user.mustChangePassword && to.path !== '/account') return '/account'
      if (!canOpenRoute(to.meta, session.allowed)) return '/home'
    } catch {
      session.clear()
      return login(to.fullPath)
    }
  })
  return router
}
