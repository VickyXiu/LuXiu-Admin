import {
  defineComponent, h, inject, mergeProps, nextTick, ref, shallowRef, watch,
  type Component, type PropType, type Slots, type SlotsType, type VNode,
} from 'vue'
import { Table, type PrimaryTableCol, type TdPrimaryTableProps, type TableRowData } from 'tdesign-vue-next'
import type { Row } from '../utils/apiClient'
import TableEmpty from './TableEmpty.vue'
import { slotEntries } from './slotEntries'
import { isMobilePageList, mainListHeight, useViewportRoom } from '../hooks/useViewportRoom'
import { tableStripeKey } from '../hooks/workspaceState'
import { t } from '../modules/localization/locale'

/** 视口很短或表格在第二屏时，给页内滚动留出读完一条记录的空间。 */
export function tableRoom(room: number, capacity: number, header: number, row: number) {
  const readable = header + Math.max(82, row)
  if (readable > capacity && room >= header + 160) return Math.floor(room)
  return Math.floor(room >= readable ? room : Math.max(readable, capacity * .56))
}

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
    const limit = ref<number>()
    const height = ref<number>()
    const cards = ref(false)
    const keys = shallowRef<Array<string | number>>([])
    function clearSelection() {
      if (!keys.value.length) return
      keys.value = []
      emit('selection-change', [])
    }
    watch(() => props.data, clearSelection)
    const root = () => table.value?.$el as HTMLElement | undefined
    const scrollBox = () => root()?.querySelector<HTMLElement>('.t-table__content')
    const schedule = useViewportRoom(root, (el, space) => {
      const threshold = Number(el.dataset.cardBelow) || 680
      const compact = space.width > 0 && space.width < threshold && !el.classList.contains('matrix-table')
      // 嵌入监控页的多段表格跟随外层工作区滚动，不分配独立表体高度。
      const automatic = el.hasAttribute('data-auto-height') && !el.closest('.page-dialog,.t-drawer')
      const primary = el.parentElement?.classList.contains('panel') && !automatic
      const pageFlow = automatic || isMobilePageList(el)
      el.toggleAttribute('data-page-flow', pageFlow)
      const fill = primary ? mainListHeight(el, space.room) : undefined
      // 仅为短表保留底部分页所需空间。长表自然展开，不叠加第二条纵向滚动条。
      el.style.minHeight = primary && pageFlow ? Math.max(0, Math.floor(space.room)) + 'px' : ''
      // 弹窗先为筛选、分页与操作底栏留位，不能再按整页容量扩张卡片。
      const dialogLimit = el.closest('.page-dialog') ? Math.max(112, Math.floor(space.room)) : undefined
      if (compact && dialogLimit) {
        el.style.setProperty('--card-room', dialogLimit + 'px')
      } else if (!pageFlow && !fill && compact && space.capacity >= 240) {
        const available = Math.floor(Math.max(space.room, Math.max(240, space.capacity * .6)))
        el.style.setProperty('--card-room', available + 'px')
      } else el.style.removeProperty('--card-room')
      limit.value = pageFlow || fill || compact ? undefined : dialogLimit ?? tableRoom(
        space.room, space.capacity,
        el.querySelector<HTMLElement>('thead')?.offsetHeight ?? 0,
        el.querySelector<HTMLElement>('tbody tr')?.offsetHeight ?? 160,
      )
      height.value = fill
      cards.value = compact
      void nextTick(() => {
        const wrap = scrollBox()
        if (!wrap?.isConnected) return
        const overflow = wrap.scrollHeight > wrap.clientHeight || wrap.scrollWidth > wrap.clientWidth
        wrap.tabIndex = overflow ? 0 : -1
        if (overflow) wrap.setAttribute('aria-label', t('table.scroll'))
        else wrap.removeAttribute('aria-label')
        for (const input of wrap.querySelectorAll<HTMLInputElement>('.selection-column input')) {
          input.setAttribute('aria-label', t(input.closest('thead') ? 'table.selectAll' : 'table.select'))
        }
      })
    })
    expose({
      clearSelection, doLayout: schedule,
      scrollTo: (options: ScrollToOptions) => scrollBox()?.scrollTo(options),
      setScrollTop: (value: number) => { const wrap = scrollBox(); if (wrap) wrap.scrollTop = value },
    })
    return () => {
      const columns = slotEntries(slots.default?.()).map((node, index) => column(node, index, cards.value))
      const config: TdPrimaryTableProps = {
        columns, cellEmptyContent: '—', data: props.data, rowKey: props.rowKey, hover: true, stripe: stripe?.value ?? false,
        loading: props.loading, height: height.value ?? props.height, maxHeight: props.maxHeight ?? limit.value,
        selectedRowKeys: keys.value,
        onSelectChange: (selected, { selectedRowData }) => {
          keys.value = selected
          emit('selection-change', selectedRowData)
        },
      }
      return h(Table as Component, mergeProps(attrs, { ...config }, {
        ref: table,
        class: ['responsive-table', { 'record-list': cards.value, 'fill-list': !!height.value }],
      }), {
        empty: slots.empty ?? (() => h(TableEmpty, { text: props.emptyText })),
      })
    }
  },
})
