import { useEventListener } from '@vueuse/core'
import { computed, shallowRef, watch, type Ref } from 'vue'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'
import type { Destination } from './navigation'

const limit = 6

/** 只保存已授权的菜单路径，标题和图标始终随当前菜单、语种和权限解析。 */
export function useRecentPages(links: Readonly<Ref<Destination[]>>, path: Readonly<Ref<string>>) {
  const session = useSessionStore()
  const key = computed(() => {
    const user = session.current
    if (!user?.userId || !user.tenant?.id || user.mustChangePassword || session.switching) return ''
    return 'luxiu:recent-pages:' + JSON.stringify([user.userId, user.tenant.id])
  })
  const pages = computed(() => new Map(links.value
    .filter(item => item.path && item.path !== '/home' && !item.frameUrl && !item.newTabUrl)
    .map(item => [item.path!, item])))
  const paths = shallowRef<string[]>([])
  const recent = computed(() => paths.value.flatMap(item => pages.value.get(item) ?? []))

  function restore() {
    paths.value = []
    if (!key.value) return
    try {
      const saved: unknown = JSON.parse(localStorage.getItem(key.value) ?? '[]')
      if (Array.isArray(saved)) paths.value = [...new Set(saved.filter(item => typeof item === 'string'))].slice(0, limit)
    } catch { /* 存储不可用时只在当前工作台中记录。 */ }
  }
  function save(next: string[]) {
    paths.value = next
    if (!key.value) return
    try {
      if (next.length) localStorage.setItem(key.value, JSON.stringify(next))
      else localStorage.removeItem(key.value)
    } catch { /* 浏览器禁用本地存储时保留内存中的记录。 */ }
  }

  const current = computed(() => pages.value.has(path.value) ? path.value : '')
  watch([key, current], ([scope, page], [previous]) => {
    if (scope !== previous) restore()
    if (scope && page) {
      save([page, ...paths.value.filter(item => item !== page && pages.value.has(item))].slice(0, limit))
    }
  }, { immediate:true })
  useEventListener('storage', event => {
    if (event.key === key.value || event.key === null) restore()
  })
  return { recent, clearRecent: () => save([]) }
}
