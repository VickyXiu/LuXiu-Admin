/** 组合式函数 --> 在当前浏览器内记住同一账号的表格列顺序和显隐。 */
import { computed, shallowRef, watch, type Ref } from 'vue'
import type { Realm } from '../utils/apiClient'
import { useSessionStore } from '../modules/identity/stores/sessionStore'

/** 页面从当前可见的字段中声明可调整的列，详情和导出由各自权限处理。 */
export interface TableColumn {
  id: string
  label: string
  prop?: string
  width?: number
  minWidth?: number
  tooltip?: boolean
}

/** 单列的本地布局状态。存储中只保存列标识及显隐。 */
interface ColumnPreference {
  id: string
  visible: boolean
}

/** 不可访问存储或保存内容损坏时，页面直接使用默认列。 */
function readPreferences(key: string): ColumnPreference[] {
  try {
    const value: unknown = JSON.parse(window.localStorage.getItem(key) ?? '[]')
    if (!Array.isArray(value)) return []
    return value.filter((item): item is ColumnPreference =>
      typeof item?.id === 'string' && typeof item?.visible === 'boolean',
    )
  } catch {
    return []
  }
}

/** 按身份域、账号、当前租户和页面隔离布局，同时按页面即时权限过滤保存的列。 */
export function useColumnPreferences(
  realm: Realm | null,
  storagePrefix: string,
  page: Readonly<Ref<string>>,
  allowed: Readonly<Ref<readonly TableColumn[]>>,
) {
  const session = useSessionStore()
  const key = computed(() => {
    if (!realm) return session.current?.userId && session.current.tenant?.id ? storagePrefix + JSON.stringify([session.current.userId, session.current.tenant.id, page.value]) : null
    const account = session[realm]?.user?.id
    const tenant = realm === 'p' ? null : session.t?.tenant?.id
    if (account == null || (realm === 't' && tenant == null)) return null
    return storagePrefix + JSON.stringify([realm, String(account), tenant == null ? null : String(tenant), page.value])
  })
  const stored = shallowRef<ColumnPreference[]>([])
  watch(key, (current) => {
    stored.value = current ? readPreferences(current) : []
  }, { immediate: true, flush: 'sync' })

  /** 只拼合当前页面允许的列，未知、重复或已失去权限的标识不会出现在布局中。 */
  const columns = computed(() => {
    const remaining = new Map(allowed.value.map((column) => [column.id, column]))
    const result: (TableColumn & ColumnPreference)[] = []
    for (const item of stored.value) {
      const column = remaining.get(item.id)
      if (!column) continue
      result.push({ ...column, visible: item.visible })
      remaining.delete(item.id)
    }
    for (const column of remaining.values()) {
      result.push({ ...column, visible: true })
    }
    return result
  })
  const visibleColumns = computed(() => columns.value.filter((column) => column.visible))

  /** 布局立即应用，本地存储不可用时仍能在当前页面调整。 */
  function save(layout: ColumnPreference[]) {
    stored.value = layout
    if (key.value === null) return
    try {
      if (layout.length) {
        window.localStorage.setItem(key.value, JSON.stringify(layout))
      } else {
        window.localStorage.removeItem(key.value)
      }
    } catch {
      // 浏览器禁用本地存储时，使用当前页面内存中的布局。
    }
  }

  /** 更新一列显隐，只处理当前获准使用的列。 */
  function toggle(id: string, visible: boolean) {
    if (!columns.value.some((column) => column.id === id)) return
    save(columns.value.map((column) => ({
      id: column.id,
      visible: column.id === id ? visible : column.visible,
    })))
  }

  /** 将指定列移动一位，超出当前可选列范围的操作不更新布局。 */
  function move(id: string, offset: -1 | 1) {
    const layout = columns.value.map(({ id, visible }) => ({ id, visible }))
    const from = layout.findIndex((column) => column.id === id)
    const to = from + offset
    if (from < 0 || to < 0 || to >= layout.length) return
    const [moved] = layout.splice(from, 1)
    layout.splice(to, 0, moved)
    save(layout)
  }

  /** 恢复当前页面默认列及顺序。 */
  function reset() {
    save([])
  }

  return { columns, visibleColumns, toggle, move, reset }
}
