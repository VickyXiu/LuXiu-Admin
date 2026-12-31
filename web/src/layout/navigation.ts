import type { Component } from 'vue'
import type { RouteMeta } from 'vue-router'
import { UserIcon as User } from 'tdesign-icons-vue-next'
import { openExternal } from '../modules/configuration/model/targets'
import { t } from '../modules/configuration/composables/localeStore'

export interface MenuNode {
  keepAlive?: boolean
  affixTab?: boolean
  key: string
  code?: string
  label: string
  icon: Component
  path?: string
  newTabUrl?: string
  frameUrl?: string
  children?: MenuNode[]
}
export interface Destination extends MenuNode { section: string }

export function pageTitle(meta: RouteMeta) {
  return meta.titleKey ? t(meta.titleKey, {}, meta.title) : meta.title ?? ''
}

export function currentItem(item: MenuNode, path: string): boolean {
  if (item.path) return path === item.path || path.startsWith(item.path + '/')
  return !!item.children?.some(child => currentItem(child, path))
}

// 侧栏和面包屑共用同一条可见菜单路径，保留各层图标和租户自定义标题。
export function menuTrail(nodes: MenuNode[], matches: (node: MenuNode) => boolean): MenuNode[] {
  for (const node of nodes) {
    if (matches(node)) return [node]
    if (!node.children) continue
    const branch = menuTrail(node.children, matches)
    if (branch.length) return [node, ...branch]
  }
  return []
}

export function activeTrail(nodes: MenuNode[], path: string, parentMenuPath?: string): MenuNode[] {
  const trail = menuTrail(nodes, node => !node.children && currentItem(node, path))
  // 没有独立菜单的子页沿用入口所在分组，不合成当前用户不可见的菜单。
  return !trail.length && parentMenuPath ? activeTrail(nodes, parentMenuPath) : trail
}

export function destinations(nodes: MenuNode[], trail: string[] = []): Destination[] {
  return nodes.flatMap(node => node.path || node.newTabUrl
    ? [{ ...node, section: trail.join(' / ') }]
    : destinations(node.children ?? [], [...trail, node.label]))
}

export function visitMenu(node: MenuNode, navigate: (path: string) => void) {
  if (node.newTabUrl) openExternal(node.newTabUrl)
  else if (node.path) navigate(node.path)
}

export function personalItem(): MenuNode {
  const path = '/account'
  return { key: path, label: t('common.account'), icon: User, path }
}
