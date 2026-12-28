interface Anchor { left: number; top: number; right: number; bottom: number }
export const clamp = (n: number, min: number, max: number) => Math.max(min, Math.min(n, max))

/** 从行的逻辑末端展开。空间不足时换边，仍保留一个可返回父级的区域。 */
export function beside(rect: Anchor, width: number, height: number, rtl: boolean, gap = 4) {
  const edge = 8
  const right = window.innerWidth - rect.right - gap - edge
  const left = rect.left - gap - edge
  const before = rtl ? left >= width || left > right : right < width && left > right
  return {
    left: clamp(before ? rect.left - gap - width : rect.right + gap, edge, window.innerWidth - width - edge),
    top: clamp(rect.top - 6, edge, window.innerHeight - height - edge),
    before,
  }
}

type Point = Pick<PointerEvent, 'clientX' | 'clientY'>

/** 指针从父项斜向下一层时，经过的同级行暂不接管。按实际浮层边界判断，兼容向左翻转。 */
export function headingToPanel(previous: Point, current: Point, panel: Anchor) {
  const dx = current.clientX - previous.clientX
  if (!dx) return false
  const distance = (dx > 0 ? panel.left : panel.right) - current.clientX
  if (distance / dx < 0) return false
  const y = current.clientY + (current.clientY - previous.clientY) * distance / dx
  return y >= panel.top - 12 && y <= panel.bottom + 12
}

/** 列表与悬浮面板共用的上下、首尾键。 */
export function focusRow(event: KeyboardEvent, scope: HTMLElement, selector: string) {
  // 收起时子项仍有布局尺寸，但已从导航数据中移除，不能再接受方向键焦点。
  const options = Array.from(scope.querySelectorAll<HTMLElement>(selector)).filter(el =>
    !el.closest('[inert], .el-collapse-transition-leave-active, .tree-row-leave-active, .el-zoom-in-top-leave-active') &&
    el.getClientRects().length)
  if (!options.length) return
  const from = options.indexOf(event.target as HTMLElement)
  const index: Record<string, number> = { ArrowDown: from + 1, ArrowUp: from - 1, Home: 0, End: options.length - 1 }
  if (!Object.hasOwn(index, event.key)) return
  event.preventDefault()
  options[(options.length + index[event.key]!) % options.length]?.focus()
}

/** 尖角顶点锚定实际点击坐标。只让内层滚动，边缘翻转时把箭头移到另一面。 */
export function positionContextMenu(panel: HTMLElement, source: HTMLElement, pointer?: { x: number; y: number }) {
  const viewport = window.visualViewport
  const width = viewport?.width ?? document.documentElement.clientWidth
  const height = viewport?.height ?? document.documentElement.clientHeight
  const x0 = viewport?.offsetLeft ?? 0
  const y0 = viewport?.offsetTop ?? 0
  const bounds = source.getBoundingClientRect()
  const y = pointer?.y ?? (bounds.top + bounds.bottom) / 2
  const x = pointer?.x ?? bounds.right
  const content = panel.firstElementChild as HTMLElement
  const availableBelow = height + y0 - y - 12
  const availableAbove = y - y0 - 12
  const above = pointer && availableBelow < content.scrollHeight + 2 && availableAbove > availableBelow
  const before = !pointer && bounds.right + panel.offsetWidth + 12 > x0 + width
  const capacity = pointer ? (above ? availableAbove : availableBelow) : height - 12
  content.style.maxHeight = Math.max(38, capacity - 2) + 'px'
  const w = panel.offsetWidth
  const h = panel.offsetHeight
  const left = clamp(pointer ? x - 16 : before ? bounds.left - w - 6 : bounds.right + 6, x0 + 6, x0 + width - w - 6)
  const top = clamp(pointer ? (above ? y - h - 6 : y + 6) : y - 16, y0 + 6, y0 + height - h - 6)
  panel.dataset.edge = pointer ? (above ? 'bottom' : 'top') : before ? 'right' : 'left'
  panel.style.left = left + 'px'
  panel.style.top = top + 'px'
  panel.style.setProperty('--tip', (clamp(pointer ? x - left : y - top, 8, (pointer ? w : h) - 8) - 1) + 'px')
  panel.style.visibility = 'visible'
}
