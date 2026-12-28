import { computed, ref, watch, type Ref } from 'vue'
import { branchKeys, filterBranches, useTreeExpansion } from '../../components/facetTree'
import type { Row } from '../../utils/apiClient'
import { menuHierarchy } from './resources'

// 企业菜单原先默认展开。折叠只影响列表，父级选项始终使用完整集合。
export function useMenuRows(rows: Ref<Row[]>, keyword = ref('')) {
  const query = computed(() => keyword.value.trim().toLowerCase())
  const tree = computed(() => menuHierarchy(rows.value))
  const filtered = computed(() => query.value
    ? filterBranches<Row & { children?: Row[] }>(tree.value, row =>
      [row.title, row.effectiveTitle, row.code, row.routePath].some(v => v?.toLowerCase().includes(query.value)))
    : tree.value)
  const branches = computed(() => branchKeys<Row & { children?: Row[] }>(filtered.value, row => row.id))
  const { expanded, active } = useTreeExpansion(query, branches)
  watch(tree, nodes => {
    expanded.value = new Set(branchKeys<Row & { children?: Row[] }>(nodes, row => row.id))
  }, { immediate: true })
  const visibleRows = computed(() => expandRows(filtered.value, active.value))
  return { visibleRows, branches, active }
}

// 已展平的数据不再携带 children，否则 Element 会再次插入原生缩进与展开箭头。
export function expandRows(nodes: Row[], expanded: Set<string>, depth = 0): Row[] {
  return nodes.flatMap(({ children, ...row }) => [
    { ...row, depth, branch: !!children?.length },
    ...(children?.length && expanded.has(row.id) ? expandRows(children, expanded, depth + 1) : []),
  ])
}
