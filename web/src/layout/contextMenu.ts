import { webAddress } from '../utils/webAddress'
import { inPermissionDomain, type Menu } from '../modules/tenancy/composables/sessionStore'
import { menuIcon } from '../components/icons/iconRegistry'
import { isEnglish, localeState, t } from '../modules/configuration/composables/messageStore'
import { defaultTexts } from '../modules/configuration/model/localeTexts'
import { englishFallbacks } from '../modules/configuration/model/englishFallbacks'
import { adminRoutes, canOpenRoute } from '../router/adminRouteRegistry'
import type { MenuNode } from './navigation'

// 导航与授权树使用同一作用域边界。授权时仍保留按钮和未显示的菜单。
export function inScope(item: Menu, superAdmin: boolean) {
  return (superAdmin || !item.superAdminOnly) && inPermissionDomain(item.permissionCode, superAdmin)
}

/** 授权树、菜单列表与导航共用标题优先级，保留服务端指定的自定义译文。 */
export function menuTitle(item: Partial<Menu>, routeKey?: string) {
  const title = item.title ?? ''
  if (item.hasCustomTranslation) return title
  const fallback = item.builtIn && isEnglish(localeState.code)
    ? (item.code === 'operations' ? 'navigation.operations' :
      routeKey ?? adminRoutes.find(row => '/' + row.path === item.routePath)?.meta?.titleKey) : undefined
  const oaKey = item.builtIn && (item.code === 'oa' || item.code?.startsWith('oa.')) ? 'menu.' + item.code : undefined
  const key = item.titleKey || oaKey || fallback
  if (key && item.builtIn && title.trim() && title !== defaultTexts[key] && title !== englishFallbacks[key]) return title
  return key ? t(key, {}, title) : title
}

// 仅用于临时请求失败。没有菜单权限证据的业务页和带参数的详情页不做兜底。
export function fallbackMenu(superAdmin: boolean, allowed: (permission?: string) => boolean): MenuNode[] {
  const permitted = (code?: string) => inPermissionDomain(code, superAdmin) && allowed(code)
  return adminRoutes.flatMap(({ path, meta }) => {
    if (!meta?.titleKey || path.includes(':') || !canOpenRoute(meta, permitted)) return []
    if (!meta.permission && !meta.anyPermission && !['home','messages'].includes(path)) return []
    const url = '/' + path
    return [{ path:url, key:url, label:t(meta.titleKey), icon:meta.navigationIcon ?? menuIcon() }]
  })
}

export function customLink(value?: string) {
  const url = webAddress(value)
  if (!url) return
  const target = new URL(url)
  if (target.protocol === 'https:' && !/^(?:localhost\.?|127\..+|\[::1\])$/i.test(target.hostname)) return url
}

export function contextMenu(items: Menu[], superAdmin: boolean, allowed: (permission?: string) => boolean): MenuNode[] {
  const nodes: MenuNode[] = []
  for (const item of [...items].sort((a, b) => a.sortNo - b.sortNo)) {
    if (item.code === 't.notice.mine' || item.routePath === '/notices/mine') continue
    if (!item.visible || !inScope(item, superAdmin)) continue
    const route = item.menuType === 'ROUTE' ? adminRoutes.find(row => '/' + row.path === item.routePath) : undefined
    // 仅允许路由自己声明的备选权限，保留菜单额外限制。
    if (!allowed(item.permissionCode) && !(item.permissionCode && route?.meta?.anyPermission?.includes(item.permissionCode) &&
      canOpenRoute(route.meta, allowed))) continue
    const label = menuTitle(item, route?.meta?.titleKey)
    const icon = menuIcon(item.icon)
    const meta = { keepAlive:item.keepAlive, affixTab:item.affixTab }
    if (item.menuType === 'GROUP') {
      const children = contextMenu(item.children ?? [], superAdmin, allowed)
      if (children.length) nodes.push({ key: item.id, label, icon, children, code: item.builtIn && !item.hasCustomTranslation ? item.code : undefined })
    } else if (item.menuType === 'EXTERNAL') {
      const url = customLink(item.url)
      if (!url || !/^[1-9]\d*$/.test(item.id)) continue
      const path = '/external/' + item.id
      if (item.openMode === 'NEW_WINDOW') nodes.push({key:path,label,icon,newTabUrl:url})
      if (item.openMode === 'EMBED') nodes.push({...meta,key:path,label,icon,path,frameUrl:url})
    } else if (item.menuType === 'REPORT' && allowed('report.view') && /^[1-9]\d*$/.test(item.reportId ?? '')) {
      const path = '/reports?reportId=' + item.reportId
      nodes.push({...meta,key:path,label,icon,path})
    } else if (item.menuType === 'ROUTE') {
      if (route?.meta && canOpenRoute(route.meta, allowed) && item.routePath !== '/account') {
        nodes.push({ ...meta, key: item.routePath!, code: item.code, path: item.routePath, label, icon })
      }
    }
  }
  return nodes
}
