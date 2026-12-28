import type { RouteRecordRaw } from 'vue-router'

export const identityPublicRoutes: RouteRecordRaw[] = [
  ...['/recover','/confirm-email'].map(path => ({ path, component: () => import('./pages/EmailLinkPage.vue'), meta:{ public:true } })),
  { path: '/oauth/callback', component: () => import('./pages/OAuthCallback.vue'), meta: { public: true } },
  { path: '/login', component: () => import('./pages/AccountLoginPage.vue'), meta: { public: true } },
]
