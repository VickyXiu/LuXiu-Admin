import { defineComponent, h, inject, mergeProps, nextTick, ref, shallowRef, type Component } from 'vue'
import { ElTable, type TableInstance } from 'element-plus'
import TableEmpty from './TableEmpty.vue'
import { mainListHeight, useViewportRoom } from '../hooks/useViewportRoom'
import { tableStripeKey } from '../hooks/workspaceState'
import { t } from '../modules/localization/locale'

/** 视口很短或表格在第二屏时，给页内滚动留出读完一条记录的空间。 */
export function tableRoom(room: number, capacity: number, header: number, row: number) {
  const readable = header + Math.max(82, row)
  // 超长明细（如整份授权变更）单行本就超过一屏。此时保留分页，在表体中滚动阅读。
  if (readable > capacity && room >= header + 160) return Math.floor(room)
  return Math.floor(room >= readable ? room : Math.max(readable, capacity * .56))
}

/** 窄容器将固定字段列表转成逐条阅读，矩阵和动态报表仍可完整横滚。 */
function labelRecords(el: HTMLElement) {
  const titles = Array.from(el.querySelectorAll<HTMLElement>('.el-table__header th'))
    .map(th => th.classList.contains('el-table-column--selection') ? t('table.select') : th.innerText.trim())
  for (const tr of el.querySelectorAll<HTMLTableRowElement>('.el-table__body tr')) {
    for (const cell of Array.from(tr.cells)) {
      const label = titles[cell.cellIndex] ?? ''
      if (cell.dataset.label !== label) cell.dataset.label = label
    }
  }
}

const AdaptiveTable = defineComponent({
  name: 'AdaptiveTable',
  inheritAttrs: false,
  setup(_, { attrs, slots, expose }) {
    const stripe = inject(tableStripeKey, null)
    const table = shallowRef<TableInstance>()
    const limit = ref<number>()
    const height = ref<number>()
    const cards = ref(false)
    let width = 0
    const schedule = useViewportRoom(() => table.value?.$el, (el, space) => {
      // 含多组行内操作或编辑控件的宽表可提前切到卡片，矩阵始终保留横向滚动。
      const cardBelow = Number(el.dataset.cardBelow) || 680
      const compact = space.width > 0 && space.width < cardBelow && !el.classList.contains('matrix-table')
      // 主表直接位于 panel，纵向堆叠的辅助表可明确保留自然高度。
      const fill = el.parentElement?.classList.contains('panel') && !el.hasAttribute('data-auto-height')
        ? mainListHeight(el, space.room) : undefined
      // 卡片表头隐藏后，直接约束滚动容器，避免 Element 重复扣除表头。空间不足时保留整页滚动。
      if (!fill && compact && space.capacity >= 240) {
        const height = Math.floor(Math.max(space.room, Math.max(240, space.capacity * .6)))
        el.style.setProperty('--card-room', height + 'px')
      } else el.style.removeProperty('--card-room')
      // 从卡片切回宽表时，下一帧再按还原后的真实表头和行高计算。
      const next = fill ?? (compact || cards.value ? undefined : tableRoom(
        space.room,
        space.capacity,
        el.querySelector<HTMLElement>('.el-table__header-wrapper')?.offsetHeight ?? 0,
        el.querySelector<HTMLElement>('.el-table__body tr')?.offsetHeight ?? 160,
      ))
      const changed = Math.abs(width - space.width) > .5 || limit.value !== next || compact !== cards.value || height.value !== fill
      // Element 收到 undefined 不会移除之前设置的行内高度。
      if (height.value && !fill) el.style.removeProperty('height')
      height.value = fill
      width = space.width
      limit.value = next
      cards.value = compact
      void nextTick(() => {
        if (!el.isConnected || compact !== cards.value) return
        if (changed) table.value?.doLayout?.()
        const wrap = el.querySelector<HTMLElement>('.el-table__body-wrapper .el-scrollbar__wrap')
        if (wrap) {
          const overflow = wrap.scrollHeight > wrap.clientHeight || wrap.scrollWidth > wrap.clientWidth
          wrap.tabIndex = overflow ? 0 : -1
          if (overflow) wrap.setAttribute('aria-label', t('table.scroll'))
          else wrap.removeAttribute('aria-label')
        }
        if (compact) labelRecords(el)
        else {
          // Element 的溢出提示只处理数据行，截断表头保留完整的原始名称。
          for (const label of el.querySelectorAll<HTMLElement>('.el-table__header th .cell, .operation-column .cell button > span, .operation-column .cell a')) {
            if (label.scrollWidth > label.clientWidth) label.title = label.textContent?.trim() ?? ''
            else label.removeAttribute('title')
          }
        }
      })
    })
    // 页面仍通过组件 ref 操作原生 Element 表格的勾选和滚动。
    expose({
      clearSelection: () => table.value?.clearSelection?.(),
      doLayout: schedule,
      scrollTo: (options: ScrollToOptions) => table.value?.scrollTo?.(options),
      setScrollTop: (value: number) => table.value?.setScrollTop?.(value),
    })
    return () => h(ElTable as Component, mergeProps({ showOverflowTooltip: !cards.value }, attrs, {
      ref: table,
      stripe: stripe?.value ?? false,
      class: ['responsive-table', { 'record-list': cards.value, 'fill-list': !!height.value }],
      height: height.value ?? attrs.height,
      maxHeight: limit.value,
      'data-select-all': t('table.selectAll'),
    }), {
      ...slots,
      empty: slots.empty ?? (() => h(TableEmpty, { text: (attrs.emptyText ?? attrs['empty-text']) as string | undefined })),
    })
  },
})

// 沿用 Element 的行、字段及选择事件泛型，保留各业务页面已有的类型检查。
export default AdaptiveTable as unknown as typeof ElTable
