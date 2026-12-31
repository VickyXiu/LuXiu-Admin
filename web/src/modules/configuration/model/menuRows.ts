import type { Row } from '../../../utils/apiClient'

// 目录表自有的行内编辑和筛选需要把当前展开的记录交给分页表。
export function expandRows(nodes: Row[], expanded: Set<string>, depth = 0): Row[] {
  return nodes.flatMap(({ children, ...row }) => [
    { ...row, depth, branch: !!children?.length },
    ...(children?.length && expanded.has(row.id) ? expandRows(children, expanded, depth + 1) : []),
  ])
}
