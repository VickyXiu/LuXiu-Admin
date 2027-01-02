import {
  defineComponent, h, inject, mergeProps, onActivated, onMounted, onUpdated, shallowRef, watch,
  type Component, type PropType, type Slots, type SlotsType, type VNode,
} from 'vue'
import { Table, type PrimaryTableCol, type TdPrimaryTableProps, type TableRowData } from 'tdesign-vue-next'
import type { Row } from '../utils/apiClient'
import TableEmpty from './TableEmpty.vue'
import { slotEntries } from './slotEntries'
import { useTableWidths } from '../hooks/useTableWidths'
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
  const operation = name === 'operation-column'
  const minWidth = props.minWidth ?? props['min-width']
  const minimum = operation ? Math.max(Number(props.width) || 0, Number(minWidth) || 0) : minWidth
  const base: PrimaryTableCol = {
    colKey: selection ? 'row-select' : props.colKey ?? props['col-key'] ?? String(node.key ?? 'column-' + index),
    width: cards ? undefined : props.width,
    // 勾选列不参与拖拽或相邻列联动；操作列保留页面为整组图标声明的宽度。
    resizable: !cards && !selection,
    minWidth: cards ? undefined : minimum,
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
  const ellipsis = !cards && !operation && props.ellipsis !== false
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
  emits: ['selection-change', 'column-resize-change'],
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
    const { width, update, resizedWidths } = useTableWidths(root)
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
      for (const col of columns) {
        if (!col.resizable || !col.colKey) continue
        const minWidth = Number(col.minWidth) || 0
        // 原生默认上限会让宽屏大列在起拖瞬间缩窄，取当前可用宽度作为上限。
        if (width.value) col.resize = { minWidth, maxWidth: Math.max(width.value, minWidth) }
        const size = resizedWidths.value?.[col.colKey]
        if (size) col.width = Math.max(size, minWidth)
      }
      const config: TdPrimaryTableProps = {
        columns, cellEmptyContent: '—', data: props.data, rowKey: props.rowKey, hover: true, stripe: stripe?.value ?? false,
        resizable: !cards, loading: props.loading, height: props.height, maxHeight: props.maxHeight,
        onColumnResizeChange: context => {
          resizedWidths.value = context.columnsWidth
          emit('column-resize-change', context)
        },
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
