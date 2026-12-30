import { computed, ref, watch, type Ref } from 'vue'

/** 批量展开遍历完整树，不依赖当前可见行。 */
export function branchKeys<T extends { children?: T[] }>(nodes: T[], key: (node: T) => string): string[] {
  return nodes.flatMap(node => node.children?.length ? [key(node), ...branchKeys(node.children, key)] : [])
}

/** 保留命中项和祖先。菜单组自身命中时保留完整的子菜单和原始操作约束。 */
export function filterBranches<T extends { children?: T[] }>(
  nodes: T[], matches: (item: T) => boolean, keepSubtree = false,
): T[] {
  const result: T[] = []
  for (const item of nodes) {
    const hit = matches(item)
    if (!item.children?.length || (hit && keepSubtree)) {
      if (hit) result.push(item)
    } else {
      const children = filterBranches(item.children, matches, keepSubtree)
      if (hit || children.length) result.push({ ...item, children })
    }
  }
  return result
}

/** 搜索期间允许继续折叠结果，清除关键字时还原普通视图。 */
export function useTreeExpansion(query: Ref<string>, branches: Ref<string[]>) {
  const expanded = ref(new Set<string>())
  const results = ref(new Set<string>())
  watch([query, branches], () => {
    if (query.value) results.value = new Set(branches.value)
  }, { immediate: true })
  const active = computed({
    get: () => query.value ? results.value : expanded.value,
    set: value => {
      if (query.value) results.value = value
      else expanded.value = value
    },
  })
  return { expanded, active }
}

export function toggleBranch(expanded: Set<string>, id: string) {
  if (expanded.has(id)) expanded.delete(id)
  else expanded.add(id)
}
