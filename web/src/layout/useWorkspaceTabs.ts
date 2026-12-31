import { MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../components/confirmAction'
import { computed, nextTick, ref, reactive, shallowReactive, watch } from 'vue'
import { onBeforeRouteLeave, onBeforeRouteUpdate, useRouter, type RouteLocationNormalizedLoaded } from 'vue-router'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'
import { t } from '../modules/configuration/composables/localeStore'
import { confirmFormClose, useBeforeUnload } from '../hooks/useUnsavedForm'
import type { PageState } from '../hooks/workspaceState'
import { canOpenRoute } from '../router/adminRouteRegistry'
import { pageTitle, type MenuNode } from './navigation'

export type TabAction = 'pin' | 'maximize' | 'refresh' | 'single' | 'left' | 'right' | 'others' | 'all'
export interface WorkspaceTab {
  readonly menu?: MenuNode
  pinned?: boolean
  serial: number
  route: RouteLocationNormalizedLoaded
  state: PageState
  scroll: number
  stale: boolean
  mounting: boolean
  dormant?: boolean
}

export const isPinned = (tab: WorkspaceTab) =>
  tab.route.path === '/home' || (tab.pinned ?? tab.menu?.affixTab === true)
export const cachePage = (tab: WorkspaceTab) => tab.menu?.keepAlive === true
export const tabDirty = (tab: WorkspaceTab) => [...tab.state.guards].some(item => item.dirty())
const tabPending = (tab: WorkspaceTab) => [...tab.state.guards].some(item => item.pending())

export function tabLabel(route: RouteLocationNormalizedLoaded, item?: MenuNode) {
  if (item) return item.label
  const title = pageTitle(route.meta)
  const key = route.params.id ?? route.params.code
  return key && !/^\d+$/.test(String(key).trim()) ? title + ' · ' + String(key) : title
}

/** 菜单禁用条件与实际执行共用同一份范围。固定页签可以刷新但不会被批量关闭。 */
export function targetTabs(tabs: WorkspaceTab[], target: WorkspaceTab, action: TabAction) {
  const at = tabs.indexOf(target)
  if (at < 0) return []
  if (action === 'refresh') return [target]
  return tabs.filter((tab, index) => {
    if (isPinned(tab)) return false
    switch (action) {
      case 'all': return true
      case 'left': return index < at
      case 'right': return index > at
      case 'others': return index !== at
      default: return index === at
    }
  })
}

const keyOf = (path: string) => path.replace(/\/$/, '')

/** 每个路径只有一份已打开状态。记录 ID 属于路径，筛选与一次性业务意图属于本页。 */
export function useWorkspaceTabs(findMenu?: (path: string) => MenuNode | undefined, initialPins?: () => string[]) {
  const router = useRouter()
  const session = useSessionStore()
  const tabs = shallowReactive<WorkspaceTab[]>([])
  const maximized = ref(false)
  const current = computed(() => tabs.find(tab => keyOf(tab.route.path) === keyOf(router.currentRoute.value.path)))
  let serial = 0
  let last: WorkspaceTab | undefined
  let processing = false
  let locating: { tab: WorkspaceTab; url: string } | undefined
  let resuming: WorkspaceTab | undefined

  const scope = computed(() => session.current && !session.switching ? String(session.epoch) : '')

  async function confirm(discard: WorkspaceTab[] = tabs) {
    if (discard.some(tabPending)) {
      MessagePlugin.info(t('workspace.saving'))
      return false
    }
    return confirmFormClose(discard.some(tabDirty), false)
  }

  useBeforeUnload(() => tabs.some(tab => tabDirty(tab) || tabPending(tab)))

  function invalidate(owner: WorkspaceTab, paths: string[]) {
    if (!tabs.includes(owner)) return
    for (const item of tabs) {
      if (!paths.includes(keyOf(item.route.path))) continue
      item.stale = true
      if (item !== owner && item === current.value && !tabDirty(item) && !tabPending(item)) {
        const fresh = reload(item)
        last = fresh
        restore(fresh)
      }
    }
  }

  function reload(previous: WorkspaceTab) {
    const tab = create(previous.route, tabs.indexOf(previous))
    tab.state.searches = previous.state.searches
    tab.scroll = previous.scroll
    return tab
  }

  function remove(items: WorkspaceTab[]) {
    for (const item of items) {
      const index = tabs.indexOf(item)
      if (index !== -1) tabs.splice(index, 1)
    }
  }

  function create(route: RouteLocationNormalizedLoaded, index = tabs.length, dormant = false) {
    const tab: WorkspaceTab = shallowReactive({
      get menu() { return (route.path === '/reports' ? findMenu?.(route.fullPath) : undefined) ?? findMenu?.(route.path) },
      pinned: tabs[index]?.pinned,
      serial: ++serial,
      // 提供给该页 useRoute 的独立快照。定位目录时原位更新，不改写路由器历史记录。
      route: shallowReactive({ ...route }),
      scroll: 0,
      stale: false,
      dormant,
      mounting: !dormant,
      state: {
        guards: shallowReactive(new Set()),
        searches: reactive({}),
        async replaceQuery(values) {
          if (tab !== current.value || tabDirty(tab) || tabPending(tab)) return
          const target = { path:tab.route.path, hash:tab.route.hash, query:{ ...tab.route.query, ...values } }
          const change = { tab, url:router.resolve(target).fullPath }
          locating = change
          try { await router.replace(target) }
          finally { if (locating === change) locating = undefined }
        },
        confirmOthers: () => confirm(tabs.filter(other => other !== tab)),
        invalidate: (...targets: string[]) => invalidate(tab, targets),
        async finish(target: string, saved: boolean) {
          if (!tabs.includes(tab) || (!saved && !await confirm([tab]))) return
          if (saved) invalidate(tab, [target])
          if (tab !== current.value) {
            remove([tab])
            return
          }
          const failure = await router.replace(target)
          if (!failure && tab !== current.value) remove([tab])
        },
      },
    })
    tabs.splice(index, index < tabs.length ? 1 : 0, tab)
    // 刷新后台页时只挂载一次，随即交还给 KeepAlive，不激活其 URL。
    void nextTick(() => { tab.mounting = false })
    return tab
  }

  function scrollHost() {
    return document.querySelector<HTMLElement>('[data-workspace-scroll]')
  }

  function restore(tab: WorkspaceTab) {
    void nextTick(() => {
      if (tab !== current.value) return
      const host = scrollHost()
      if (host) host.scrollTop = tab.scroll
      else if (window.scrollY !== tab.scroll) window.scrollTo({ top: tab.scroll, behavior: 'instant' })
    })
  }

  function hasNewIntent(route: RouteLocationNormalizedLoaded, tab: WorkspaceTab) {
    // 再次点击业务链接时重新应用筛选，即使地址未变。直接切签保留用户在表格内的检索。
    if (locating?.tab === tab && locating.url === route.fullPath) return false
    const intent = route.meta.intentQuery
    if (route.path === '/oa/tasks' || route.path === '/oa/instances') {
      if (route.fullPath !== tab.route.fullPath) return true
      if (route.query.ccId && resuming !== tab && last !== tab) return true
    }
    if (route.path === '/messages') {
      if (tab.route.query.category && !route.query.category) return true
      if (tab.route.query.unreadOnly && !route.query.unreadOnly) return true
      if (route.query.unreadOnly && last !== tab && resuming !== tab) return true
    }
    // 从公告深链后退到无查询参数的列表时，同样要清理页签中的详情状态。
    if (['/notices','/messages'].includes(route.path) && tab.route.query.detail && !route.query.detail) return true
    if (resuming !== tab && ((intent && route.query[intent]) || (['/users','/tenants','/messages'].includes(route.path) && route.query.detail)) && last !== tab) return true
    return route.fullPath !== tab.route.fullPath &&
      (Object.keys(route.query).length > 0 || tab.route.query.action !== undefined)
  }

  watch([scope, router.currentRoute], ([identity, route], old) => {
    if (identity !== old?.[0] || !identity) {
      maximized.value = false
      tabs.splice(0)
      last = undefined
    }
    if (!identity || route.meta.public || !canOpenRoute(route.meta, session.allowed)) return
    // 固定页签仅登记导航，首次点击时由路由器正常加载页面和执行权限检查。
    if (!tabs.length && initialPins) {
      for (const path of initialPins()) {
        const pin = router.resolve(path)
        if (pin.meta.public || !canOpenRoute(pin.meta,session.allowed) || tabs.some(tab => tab.route.path === pin.path)) continue
        if (pin.path === route.path && path !== '/home' && pin.fullPath !== route.fullPath) continue
        if (pin.path === route.path) create(route)
        else create({ ...pin, name:pin.name ?? undefined, matched:[] }, tabs.length, true)
      }
    }
    if (last) last.scroll = scrollHost()?.scrollTop ?? window.scrollY
    let tab = current.value
    if (!tab) tab = create(route)
    else if (tab.dormant) tab = create(route,tabs.indexOf(tab))
    else if (locating?.tab === tab && locating.url === route.fullPath) Object.assign(tab.route, route)
    else if (hasNewIntent(route, tab)) tab = create(route, tabs.indexOf(tab))
    else if (tab.stale && !tabDirty(tab) && !tabPending(tab)) tab = reload(tab)
    last = tab
    restore(tab)
  }, { immediate: true })

  onBeforeRouteLeave(() => !scope.value || confirm())
  onBeforeRouteUpdate(async to => {
    // 一次性凭据只能在发起页当场交付。普通保存/读取仍可正常切换标签。
    if (scope.value && current.value && [...current.value.state.guards].some(guard => guard.delivering?.())) {
      MessagePlugin.info(t('workspace.delivering'))
      return false
    }
    const existing = tabs.find(item => keyOf(item.route.path) === keyOf(to.path))
    const owner = current.value
    // 切页保留 KeepAlive 草稿。关闭、刷新及同页新意图会丢弃内容，仍走原放弃确认。
    if (owner && existing !== owner && !processing && !cachePage(owner) && (tabDirty(owner) || tabPending(owner))) {
      if (!await confirm([owner])) return false
    } else if (owner && existing !== owner && !processing && tabDirty(owner)) {
      if (tabPending(owner)) {
        MessagePlugin.info(t('workspace.saving'))
        return false
      }
      try {
        await confirmAction(t('workspace.keepDraft'), t('workspace.unsaved'), t('form.confirm'), t('workspace.edit'))
      } catch { return false }
      if (owner !== current.value || tabPending(owner)) return false
    }
    if (existing && hasNewIntent(to, existing)) return confirm([existing])
  })

  async function navigate(path: string) {
    const target = tabs.find(tab => keyOf(tab.route.path) === keyOf(path))
    resuming = target
    try { await router.push(target?.route.fullPath ?? path) }
    finally { if (resuming === target) resuming = undefined }
  }

  async function act(action: TabAction, target?: WorkspaceTab) {
    if (!target || processing || !tabs.includes(target)) return
    if (action === 'pin') {
      if (target.route.path !== '/home') target.pinned = !isPinned(target)
      return
    }
    if (action === 'maximize') {
      const identity = scope.value
      const path = target.route.path
      if (current.value !== target) await navigate(path)
      // 首次打开固定页签时，路由加载完成后会替换占位页签。
      if (scope.value === identity && current.value?.route.path === path) maximized.value = !maximized.value
      return
    }
    if (action === 'refresh' && target.dormant) return navigate(target.route.path)
    const affected = targetTabs(tabs, target, action)
    if (!affected.length) return
    const identity = scope.value
    processing = true
    try {
      if (!await confirm(affected) || identity !== scope.value || !tabs.includes(target)) return
      if (action === 'refresh') {
        const fresh = create(target.route, tabs.indexOf(target))
        if (fresh === current.value) {
          last = fresh
          restore(fresh)
        }
        MessagePlugin.success(t('workspace.updated', { title: tabLabel(target.route, target.menu) }))
        return
      }
      const active = current.value
      if (!active || !affected.includes(active)) {
        remove(affected)
        return
      }
      const i = tabs.indexOf(active)
      const survivor = [...tabs.slice(i + 1), ...tabs.slice(0, i).reverse()].find(tab => !affected.includes(tab))
      const path = survivor?.route.fullPath ?? '/home'
      if (path !== router.currentRoute.value.fullPath && await router.replace(path)) return
      if (identity !== scope.value) return
      remove(affected)
      if (!current.value) {
        last = create(router.currentRoute.value)
        restore(last)
      }
    } finally {
      processing = false
    }
  }

  return { tabs, current, maximized, navigate, act, confirm, scope }
}
