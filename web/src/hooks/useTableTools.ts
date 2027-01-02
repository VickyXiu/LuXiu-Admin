import { computed, hasInjectionContext, inject, reactive } from 'vue'
import { routeLocationKey } from 'vue-router'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'
import { t } from '../modules/configuration/composables/localeStore'
import { useColumnPreferences } from './useColumnPreferences'

/** 仅传入可隐藏的业务列。行标识、勾选和操作列始终保留，由业务页面决定权限。 */
export function useTableTools(
  path: string, fields: Record<string, string | { labelKey: string; initialAfter: string }>,
  exportPermission?: string, defaultHidden: readonly string[] = [],
) {
  const session = useSessionStore()
  const allowed = computed(() => Object.entries(fields).map(([id, key]) => ({
    id, label: t(typeof key === 'string' ? key : key.labelKey),
    ...(typeof key === 'object' && { initialAfter: key.initialAfter }),
    ...(defaultHidden.includes(id) && { defaultHidden: true }),
  })))
  // 同一路由可有多张表，不同路由也可能复用同一查询接口。忽略检索参数和临时跳转意图。
  const route = hasInjectionContext() ? inject(routeLocationKey, null) : null
  const table = computed(() => route?.path && route.path !== path ? JSON.stringify([route.path, path]) : path)
  const prefs = useColumnPreferences('luxiu:table-columns:', table, allowed)
  const shown = computed(() => new Set(prefs.visibleColumns.value.map(column => column.id)))
  return reactive({
    path, fullscreen: false, showFilters: true, columns: prefs.columns, toggle: prefs.toggle, reset: prefs.reset,
    visibleIds: computed(() => [...shown.value]), move: prefs.move,
    visible: (id: string) => shown.value.has(id),
    canExport: computed(() => !!exportPermission && session.allowed(exportPermission)),
  })
}

export type TableTools = ReturnType<typeof useTableTools>
