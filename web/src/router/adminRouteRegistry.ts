import { ImageIcon } from 'tdesign-icons-vue-next'
import type { Component } from 'vue'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'
import type { RouteLocationNormalized, RouteRecordRaw } from 'vue-router'
declare module 'vue-router' {
  interface RouteMeta {
    public?: boolean
    title?: string
    titleKey?: string
    group?: string
    groupKey?: string
    permission?: string
    anyPermission?: string[]
    menuCode?: string
    intentQuery?: string
    parentMenuPath?: string
    navigationIcon?: Component
  }
}

/** 菜单、快速跳转、路由守卫以及已打开的标签页共用同一判定。 */
export function canOpenRoute(meta: NonNullable<RouteRecordRaw['meta']>, allowed: (code?: string) => boolean) {
  return allowed(meta.permission) && (!meta.anyPermission || meta.anyPermission.some(allowed))
}

const records = () => import('../modules/organization/pages/DirectoryPage.vue')
const settings = () => import('../modules/configuration/pages/SettingsPage.vue')
const notices = () => import('../modules/collaboration/pages/NoticesPage.vue')
const noticeLink = (mine: boolean, to: Pick<RouteLocationNormalized, 'params' | 'query' | 'hash'>) => {
  const { detail, ...query } = to.query
  const id = to.params.id ? String(to.params.id) : detail
  return mine
    ? { path:'/messages', query:{ ...query, category:'NOTICE', detail:id }, hash:to.hash }
    : { path:'/notices', query:{ ...query, detail:id }, hash:to.hash }
}

export const adminRoutes: RouteRecordRaw[] = [
  { path: 'tenant-packages', component: records, props: { resource: 'tenant-packages' }, meta: { titleKey: 'platform.packages.title', anyPermission: ['system.packages.view','system.packages.manage'] } },
  { path: 'regions', component: () => import('../modules/configuration/pages/RegionsPage.vue'), meta: { titleKey: 'regions.title', permission: 'settings.manage' } },
  { path: 'auth-providers', component: () => import('../modules/configuration/pages/AuthProvidersPage.vue'), meta: { titleKey: 'authx.title', anyPermission: ['settings.view','settings.manage'] } },
  { path: 'site-settings', component: () => import('../modules/configuration/pages/SiteSettingsPage.vue'), meta: { titleKey: 'site.settings', anyPermission: ['settings.view','settings.manage'] } },
  { path: 'runtime-logs', component: () => import('../modules/operations/pages/EventLogPage.vue'), props: { runtime:true }, meta: { titleKey: 'audit.runtime.title', permission: 'audit.view' } },
  { path: 'cache-monitor', component: () => import('../modules/operations/pages/CacheGroupsPage.vue'), meta: { titleKey: 'operations.cache.title', permission: 'ops.view' } },
  { path: 'interface-docs', component: () => import('../modules/operations/pages/InterfaceDocsPage.vue'), meta: { titleKey: 'apiDocumentation.interfaces.title', permission: 'ops.view' } },
  { path: 'report-datasets', component: () => import('../modules/reporting/pages/DefinitionPage.vue'), props: { resource: 'report-datasets' }, meta: { titleKey: 'reports.datasets.title', permission: 'datasets.manage' } },
  { path: 'external/:id(\\d+)', component: () => import('../modules/configuration/pages/EmbeddedMenuPage.vue'), props:true, meta: { titleKey:'menus.external' } },
  { path: 'reports', component: () => import('../modules/reporting/pages/DefinitionPage.vue'), props: { resource: 'reports' }, meta: { titleKey: 'insights.reports', intentQuery: 'reportId', permission: 'report.view' } },
  { path: 'print-templates', component: () => import('../modules/reporting/pages/DefinitionPage.vue'), props: { resource: 'print-templates' }, meta: { titleKey: 'printing.templates.title', permission: 'print.view' } },
  { path: 'audit-logs', component: () => import('../modules/operations/pages/EventLogPage.vue'), meta: { titleKey: 'monitor.audit', permission: 'audit.view' } },
  { path: 'ops-schema', name: 'ops-schema', component: () => import('../modules/operations/pages/SchemaBrowserPage.vue'), meta: { titleKey:'operations.structure.title', permission:'ops.view', parentMenuPath:'/ops-monitor' } },
  { path: 'ops-monitor', component: () => import('../modules/operations/pages/RuntimeOverviewPage.vue'), meta: { titleKey: 'monitor.title', permission: 'ops.view' } },
  { path: 'ops-tasks', component: () => import('../modules/operations/pages/OperationsPage.vue'), meta: { titleKey: 'monitor.tasks', intentQuery:'taskId', permission: 'ops.view' } },
  { path: 'online-users', component: () => import('../modules/operations/pages/OperationsPage.vue'), props: { online: true }, meta: { titleKey: 'operations.onlineUsers.title', permission: 'ops.view' } },
  { path: 'open-api/settings', component: () => import('../modules/openapi/pages/OpenPoliciesPage.vue'), meta: { titleKey: 'openapi.settings.title', permission: 'settings.manage' } },
  { path: 'open-api/apps', component: () => import('../modules/openapi/pages/AppCatalogPage.vue'), meta: { titleKey: 'openapi.apps.title', intentQuery:'detail', permission: 'openapi.view' } },
  { path: 'open-api/calls', component: () => import('../modules/openapi/pages/CallRecordsPage.vue'), meta: { titleKey: 'openapi.callRecords.title', permission: 'openapi.view' } },
  { path: 'devtools/codegen', component: () => import('../modules/devtools/pages/DatabasePreviewPage.vue'), meta: { titleKey: 'devtools.codegen.title', permission: 'ops.view' } },
  { path: 'devtools/icons', component: () => import('../modules/devtools/pages/IconLibraryPage.vue'), meta: { menuCode:'icon-library', titleKey:'devtools.icons.title', permission:'ops.view', navigationIcon:ImageIcon } },
  { path: 'devtools/form-builder', component: () => import('../modules/devtools/pages/FormBuilderPage.vue'), meta: { titleKey: 'devtools.formBuilder.title', permission: 'ops.view' } },
  { path: 'languages', component: settings, props: { resource: 'languages' }, meta: { titleKey: 'localization.system.title', permission: 'languages.manage' } },
  { path: 'lang-texts', component: settings, props: { resource: 'lang-texts' }, meta: { titleKey: 'settings.translations', permission: 'languages.manage' } },
  { path: 'notification-rules', component: () => import('../modules/collaboration/pages/NotificationRulesPage.vue'), meta: { titleKey: 'notificationRules.title', anyPermission: ['settings.view','settings.manage'] } },
  { path: 'parameters', component: settings, props: { resource: 'parameters' }, meta: { titleKey: 'settings.parameters', intentQuery: 'groupCode', anyPermission: ['settings.view','settings.manage'] } },
  { path: 'storage-configs', component: settings, props: { resource: 'storage-configs' }, meta: { titleKey: 'storage.title', anyPermission: ['settings.view','settings.manage'] } },
  { path: 'files', component: settings, props: { resource: 'files' }, meta: { titleKey: 'settings.files', anyPermission: ['file.view','file.manage','file.upload','file.download','file.delete','file.restore','file.purge','file.transfer'] } },
  { path: '', redirect: '/home' },
  { path: 'home', component: () => import('../modules/collaboration/pages/HomePage.vue'), meta: { titleKey: 'workbench.home.title' } },
  { path: 'messages', component: () => import('../modules/collaboration/pages/MessagesPage.vue'), meta: { titleKey: 'messages.center.title', intentQuery:'category' } },
  { path: 'oa/start', component: () => import('../modules/oa/pages/StartPage.vue'), meta: { titleKey: 'menu.oa.start', permission: 'oa.start' } },
  { path: 'oa/instances', component: () => import('../modules/oa/pages/ApprovalCenterPage.vue'), props: { section: 'instances' }, meta: { titleKey: 'menu.oa.instances', intentQuery: 'detail', anyPermission: ['oa.instance.view', 'oa.cc.view', 'oa.monitor'] } },
  { path: 'oa/tasks', component: () => import('../modules/oa/pages/ApprovalCenterPage.vue'), props: { section: 'tasks' }, meta: { titleKey: 'menu.oa.tasks', intentQuery: 'taskId', anyPermission: ['oa.task.view', 'oa.cc.view', 'oa.delegate.manage'] } },
  { path: 'oa/definitions', component: () => import('../modules/oa/pages/DefinitionsPage.vue'), meta: { titleKey: 'menu.oa.definitions', permission: 'oa.definition.view' } },
  { path: 'notices/mine', redirect: to => noticeLink(true,to) },
  { path: 'notices', component: notices, meta: { titleKey: 'notice.manage.title', permission: 'notice.view', intentQuery: 'detail' } },
  { path: 'notices/mine/:id(\\d+)', redirect: to => noticeLink(true, to) },
  { path: 'notices/manage/:id(\\d+)', redirect: to => noticeLink(false, to) },
  // 无视角的历史链接须等全局守卫恢复会话后才能判断权限。
  { path: 'notices/:id(\\d+)', component: notices, beforeEnter: to => noticeLink(!useSessionStore().allowed('notice.view'), to) },
  { path: 'account', component: () => import('../modules/tenancy/pages/ProfilePage.vue'), meta: { titleKey: 'common.account' } },
  { path: 'menus', component: records, props: { resource: 'menus' }, meta: { titleKey: 'menus.title', permission: 'menus.manage' } },
  { path: 'tenants', component: records, props: { resource: 'tenants' }, meta: { titleKey: 'platform.tenants.title', intentQuery: 'expiryBucket', anyPermission: ['system.tenants.view','system.tenants.manage'] } },
  { path: 'orgs', component: records, props: { resource: 'orgs' }, meta: { titleKey: 'organization.departments.title', anyPermission: ['dept.view','dept.manage'] } },
  { path: 'positions', component: records, props: { resource: 'positions' }, meta: { titleKey: 'organization.positions.title', anyPermission: ['position.view','position.manage'] } },
  { path: 'roles', component: records, props: { resource: 'roles' }, meta: { titleKey: 'organization.roles.title', anyPermission: ['role.view','role.manage'] } },
  { path: 'users', component: records, props: { resource: 'users' }, meta: { titleKey: 'organization.users.title', anyPermission: ['user.view','user.manage','user.assign','user.reset_password','user.unlock'] } },
  { path: 'dicts/:id(\\d+)/items', component: () => import('../modules/configuration/pages/TenantDictionaryPage.vue'), meta: { titleKey: 'configuration.dictionaryItems.title', anyPermission: ['dict.view','dict.manage'] } },
  { path: 'dicts', component: () => import('../modules/configuration/pages/TenantDictionaryPage.vue'), meta: { titleKey: 'configuration.dictionaries.title', anyPermission: ['dict.view','dict.manage'] } },
]
