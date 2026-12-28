import { Comment, Fragment, Text, defineComponent, h, type Component, type VNode } from 'vue'
import { ElButton, ElTooltip, ElDropdown, ElDropdownItem, ElDropdownMenu } from 'element-plus'
import { MoreFilled } from '@element-plus/icons-vue'
import { isDanger, tableActionTooltip, tableIcons, type TableAction } from './tableActions'
import { t } from '../modules/localization/locale'

// v-if / template / v-for 产生的占位和片段不计入可用操作数。
function actions(nodes: VNode[]): VNode[] {
  return nodes.flatMap(node => {
    if (node.type === Fragment) return actions(node.children as VNode[])
    return node.type === Comment || node.type === Text ? [] : [node]
  })
}

export default defineComponent({
  name: 'RowActions',
  setup(_, { slots }) {
    return () => {
      const items = actions(slots.default?.() ?? [])
      if (items.length <= 3) return items
      const danger = (node: VNode) => isDanger(node.props?.action)
      const remaining = items.slice(2).sort((a, b) => Number(danger(a)) - Number(danger(b)))
      const label = t('table.more')
      const dropdown = h(ElDropdown, {
        trigger: 'click', placement: 'bottom-end', popperClass: 'record-menu',
      }, {
        default: () => h(ElButton, {
          text: true, icon: MoreFilled, class: 'table-action row-more', 'aria-label': label,
        }),
        dropdown: () => h(ElDropdownMenu, null, () => remaining.map((node, index) => {
          const { action, disabled, hint, label, onClick } = node.props!
          return h(ElDropdownItem as Component, {
            key: index, title: hint, disabled, onClick, icon: tableIcons[action as TableAction],
            class: { 'danger-action': danger(node) },
            divided: danger(node) && (index === 0 || !danger(remaining[index - 1])),
          }, () => label)
        })),
      })
      return [...items.slice(0, 2), h(ElTooltip, { ...tableActionTooltip, content:label }, {
        default: () => h('span', { class: 'table-action-wrap' }, [dropdown]),
      })]
    }
  },
})
