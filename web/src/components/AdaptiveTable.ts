import {
  defineComponent, h, inject, mergeProps, onActivated, onMounted, onUpdated, shallowRef, watch,
  type Component, type PropType, type Slots, type SlotsType, type VNode,
} from 'vue'
import { Table, type PrimaryTableCol, type TdPrimaryTableProps, type TableRowData } from 'tdesign-vue-next'
import type { Row } from '../utils/apiClient'
import TableEmpty from './TableEmpty.vue'
import { slotEntries } from './slotEntries'
import { useElementBounding } from '@vueuse/core'
import { tableStripeKey } from '../hooks/workspaceState'
import { t } from '../modules/configuration/composables/localeStore'

/** 业务页以 Vue 模板声明列与单元格，TDesign 负责表格渲染和选择。 */
export const RecordColumn = defineComponent({
  name: 'RecordColumn',
  props: {
    title: String, colKey: String, className: String, type: String,
    width: [String, Number], minWidth: [String, Number], align: String, fixed: String,
    ellipsis: Boolean, selectable: Function,
  },
  slots: Object as SlotsType<{ default: { row: Row; rowIndex: number }; header: {} }>,
  render: () => null,
})

function column(node: VNode, index: number, cards: boolean): PrimaryTableCol {
  const props = node.props!
  const slots = node.children as Slots | null
  const selection = props.type === 'multiple'
  const label = selection ? t('table.select') : props.title ?? ''
  const name = props.className ?? props['class-name']
  const base: PrimaryTableCol = {
    colKey: selection ? 'row-select' : props.colKey ?? props['col-key'] ?? String(node.key ?? 'column-' + index),
    width: cards ? undefined : props.width,
    minWidth: cards ? undefined : props.minWidth ?? props['min-width'],
    fixed: cards ? undefined : props.fixed,
    align: props.align,
    className: selection ? 'selection-column' : name,
    attrs: { 'data-label': label, ...(selection ? { 'data-select-all': t('table.selectAll') } : {}) },
  }
  if (selection) {
    return {
      ...base, type: 'multiple',
      disabled: ({ row, rowIndex }) => props.selectable ? !props.selectable(row, rowIndex) : false,
    }
  }
  const ellipsis = !cards && name !== 'operation-column' && props.ellipsis !== false
  return {
    ...base, ellipsis, ellipsisTitle: !cards,
    title: slots?.header ? () => slots.header!() : label,
    cell: slots?.default ? (_, context) => h('div', { class: 'record-cell' }, slots.default!(context)) : undefined,
  }
}

export default defineComponent({
  name: 'AdaptiveTable',
  inheritAttrs: false,
  props: {
    data: { type: Array as PropType<TableRowData[]>, required: true },
    rowKey: { type: String, default: 'id' },
    loading: Boolean,
    emptyText: String,
    maxHeight: [String, Number],
    height: [String, Number],
  },
  emits: ['selection-change'],
  setup(props, { attrs, slots, expose, emit }) {
    const stripe = inject(tableStripeKey, null)
    const table = shallowRef<InstanceType<typeof Table>>()
    const keys = shallowRef<Array<string | number>>([])
    function clearSelection() {
      if (!keys.value.length) return
      keys.value = []
      emit('selection-change', [])
    }
    watch(() => props.data, clearSelection)
    const root = () => table.value?.$el as HTMLElement | undefined
    const scrollBox = () => root()?.querySelector<HTMLElement>('.t-table__content')
    // 宽度仅用于切换卡片和表格列，纵向空间由所在布局分配。
    const { width, update } = useElementBounding(root, { windowScroll: false })
    onActivated(update)
    function labelControls() {
      const wrap = scrollBox()
      if (!wrap) return
      wrap.tabIndex = 0
      wrap.setAttribute('aria-label', t('table.scroll'))
      for (const input of wrap.querySelectorAll<HTMLInputElement>('.selection-column input')) {
        input.setAttribute('aria-label', t(input.closest('thead') ? 'table.selectAll' : 'table.select'))
      }
    }
    onMounted(labelControls)
    onUpdated(labelControls)
    expose({
      clearSelection, doLayout: update,
      scrollTo: (options: ScrollToOptions) => scrollBox()?.scrollTo(options),
      setScrollTop: (value: number) => { const wrap = scrollBox(); if (wrap) wrap.scrollTop = value },
    })
    return () => {
      const threshold = Number(attrs['data-card-below']) || 680
      const cards = width.value > 0 && width.value < threshold && !root()?.classList.contains('matrix-table')
      const columns = slotEntries(slots.default?.()).map((node, index) => column(node, index, cards))
      const config: TdPrimaryTableProps = {
        columns, cellEmptyContent: '—', data: props.data, rowKey: props.rowKey, hover: true, stripe: stripe?.value ?? false,
        loading: props.loading, height: props.height, maxHeight: props.maxHeight,
        selectedRowKeys: keys.value,
        onSelectChange: (selected, { selectedRowData }) => {
          keys.value = selected
          emit('selection-change', selectedRowData)
        },
      }
      return h(Table as Component, mergeProps(attrs, { ...config }, {
        ref: table,
        class: ['responsive-table', { 'record-list': cards }],
      }), {
        empty: slots.empty ?? (() => h(TableEmpty, { text: props.emptyText })),
      })
    }
  },
})
