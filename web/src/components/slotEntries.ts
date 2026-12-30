import { Comment, Fragment, isVNode, type VNode } from 'vue'

/** 列和选项均可由 v-for / v-if 生成，保留声明顺序与作用域插槽。 */
export function slotEntries(nodes: unknown): VNode[] {
  if (!Array.isArray(nodes)) return []
  return nodes.flatMap(node => {
    if (!isVNode(node) || node.type === Comment) return []
    return node.type === Fragment ? slotEntries(node.children) : node.props ? [node] : []
  })
}
