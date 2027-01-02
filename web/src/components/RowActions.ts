import { defineComponent, h, inject, ref, type VNode } from 'vue'
import { routerKey } from 'vue-router'
import { Button, Dropdown, Tooltip, type DropdownOption } from 'tdesign-vue-next'
import { EllipsisIcon } from 'tdesign-icons-vue-next'
import { isDanger, tableActionTooltip, tableIcons, useTableActionTooltip, type TableAction } from './tableActions'
import { slotEntries } from './slotEntries'
import { t } from '../modules/configuration/composables/localeStore'

export default defineComponent({
  name: 'RowActions',
  setup(_, { slots }) {
    const router = inject(routerKey, null)
    const menuOpen = ref(false)
    const { visible, overlayInnerClassName, onVisibleChange, triggerEvents } = useTableActionTooltip()
    return () => {
      const items = slotEntries(slots.default?.())
      if (items.length <= 3) return items
      const danger = (node: VNode) => isDanger(node.props?.action)
      const remaining = items.slice(2).sort((a, b) => Number(danger(a)) - Number(danger(b)))
      const options = remaining.map<DropdownOption>((node, index) => {
        const { action, disabled, hint, label, onClick, to } = node.props!
        return {
          value: index, disabled: disabled === '' || !!disabled,
          content: () => h('span', { title: hint }, label),
          prefixIcon: () => h(tableIcons[action as TableAction]),
          theme: danger(node) ? 'error' : 'default',
          divider: !danger(node) && !!remaining[index + 1] && danger(remaining[index + 1]),
          onClick: (_, { e }) => {
            // TDesign 默认延迟关闭。回调可能立即打开弹窗，先撤下该行的 Teleport，再交给 Vue 卸载。
            const menu = e.target instanceof Element ? e.target.closest<HTMLElement>('.record-menu') : null
            if (menu?.hidden) return
            if (menu) menu.hidden = true
            menuOpen.value = false
            return to ? router?.push(to) : onClick?.(e)
          },
        }
      })
      const label = t('table.more')
      const dropdown = h(Dropdown, {
        trigger: 'click', placement: 'bottom-right', maxColumnWidth: 'var(--lx-dropdown-width)', options,
        hideAfterItemClick: false,
        popupProps: {
          visible: menuOpen.value, onVisibleChange: (open: boolean) => { menuOpen.value = open },
          overlayClassName: 'record-menu', destroyOnClose: true, popperOptions: { strategy: 'fixed' },
        },
      }, {
        default: () => h(Button, {
          theme: 'default', variant: 'text', class: 'table-action row-more', 'aria-label': label,
        }, { icon: () => h(EllipsisIcon), default: () => h('span', { class: 'sr-only' }, label) }),
      })
      return [...items.slice(0, 2), h(Tooltip, { ...tableActionTooltip, overlayInnerClassName, visible: visible.value, onVisibleChange, content: label }, {
        default: () => h('span', { class: 'table-action-wrap', ...triggerEvents }, [dropdown]),
      })]
    }
  },
})
