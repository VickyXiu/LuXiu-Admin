import type { RouteRecordRaw } from 'vue-router'

export const identityPublicRoutes: RouteRecordRaw[] = [
  ...['/recover','/confirm-email'].map(path => ({ path, component: () => import('../modules/tenancy/pages/EmailLinkPage.vue'), meta:{ public:true } })),
  { path: '/oauth/callback', component: () => import('../modules/tenancy/pages/OAuthCallbackPage.vue'), meta: { public: true } },
  { path: '/login', component: () => import('../modules/tenancy/pages/AccountLoginPage.vue'), meta: { public: true } },
]
