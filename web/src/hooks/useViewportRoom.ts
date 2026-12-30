import { onActivated, onBeforeUnmount, onDeactivated, onMounted, onUpdated } from 'vue'

const workspaceScroll = '[data-workspace-scroll]'
const region = '.t-dialog__body,[data-scroll-region],.workspace-page:has(.table-maximized)'
const trailing = '.pager,.list-footer,.table-footer,[data-reserve-space]'

/** 只有桌面工作区的主列表占满剩余高度，弹窗、抽屉和移动端保留自然高度。 */
export function mainListHeight(root: HTMLElement, room: number) {
  if (window.innerWidth <= 900 || !root.closest(workspaceScroll) ||
      root.closest('.t-dialog,[data-scroll-region]')) return undefined
  return Math.max(320, Math.floor(room))
}

/** 普通手机页面由文档统一滚动，弹窗、抽屉和全屏表格仍有独立滚动区。 */
export function isMobilePageList(root: HTMLElement) {
  return window.innerWidth <= 900 && !!root.closest('.workspace-main,.workspace-page') &&
    !root.closest(region + ',.t-dialog,.t-drawer')
}

/** 消息列表、未加载到任何目录的独立空态也按工作区主表的规则布局。 */
export function useMainListRoom(element: () => HTMLElement | undefined | null) {
  useViewportRoom(element, (el, { room }) => {
    const height = mainListHeight(el, room)
    el.style.height = height ? height + 'px' : ''
    el.style.minHeight = isMobilePageList(el) ? Math.max(0, Math.floor(room)) + 'px' : ''
  })
}

/** 只在分页器主动翻页时定位关联列表，不干扰缓存标签恢复阅读位置。 */
export function revealPageStart(pager?: HTMLElement) {
  if (!pager?.isConnected) return
  const target = pager.previousElementSibling
  const table = target?.matches('.responsive-table') ? target : target?.querySelector('.responsive-table')
  if (!(table instanceof HTMLElement)) return
  const wrap = table.querySelector<HTMLElement>('.t-table__content')
  if (wrap) wrap.scrollTop = 0
  if (!table.classList.contains('record-list')) return

  const box = table.closest<HTMLElement>(region)
  const top = box?.getBoundingClientRect().top
    ?? document.querySelector('.workspace-top, .workspace-header')?.getBoundingClientRect().bottom ?? 0
  const delta = table.getBoundingClientRect().top - top - 8
  if (delta >= 0) return
  const host = box ?? (isMobilePageList(table) ? null : table.closest<HTMLElement>(workspaceScroll))
  if (host) host.scrollTop += delta
  else window.scrollBy({ top: delta, behavior: 'instant' })
  if (pager.querySelector(':focus-visible')) {
    table.tabIndex = -1
    table.focus({ preventScroll: true })
  }
}

/** 计算视口或独立滚动区内可用的高度。只扣除实际出现的相邻分页和底栏。 */
export function viewportRoom(root: HTMLElement) {
  const bounds = root.getBoundingClientRect()
  const box = root.closest<HTMLElement>(region)
  const vv = window.visualViewport
  const host = box || isMobilePageList(root) ? null : root.closest<HTMLElement>(workspaceScroll)
  // 桌面浮动画布的内边界小于视口。独立弹窗与移动页仍使用自己的可见区域。
  const origin = host ? host.getBoundingClientRect().top + host.clientTop : 0
  const end = Math.min(window.innerHeight, vv?.height ?? Infinity, host?.clientHeight ? origin + host.clientHeight : Infinity)
  const start = bounds.top + (host?.scrollTop ?? window.scrollY)
  let room = end - start
  let base = end - origin - (document.querySelector<HTMLElement>('.workspace-top, .workspace-header')?.offsetHeight ?? 0)
  if (box) {
    const dialog = box.closest<HTMLElement>('.t-dialog')
    const outer = dialog?.getBoundingClientRect()
    const top = box.getBoundingClientRect().top
    const style = getComputedStyle(box)
    const footer = dialog?.querySelector<HTMLElement>(':scope > .t-dialog__footer')
    const bottom = (footer?.offsetHeight ?? 0) + (parseFloat(style.paddingBottom) || 0)
    // 短内容对话框还没有长到上限，不能把它当前的内容高度当作上限。
    const limit = dialog ? parseFloat(getComputedStyle(dialog).maxHeight) : NaN
    const capacity = outer && Number.isFinite(limit) ? limit - (top - outer.top) : end - top
    base = Math.min(end - top, capacity) - bottom
    room = base - (bounds.top - top + box.scrollTop)
  }
  const content = !box && root.closest<HTMLElement>('main.content')
  const inset = content ? parseFloat(getComputedStyle(content).paddingBottom) : NaN
  let reserve = box ? 2 : (Number.isFinite(inset) ? inset : 16) + 2
  let node: HTMLElement | null = root
  while (node && node !== box && !node.matches('.workspace-page,main,body')) {
    const next: Element | null = node.nextElementSibling
    if (next instanceof HTMLElement && next.matches(trailing)) {
      const rect = next.getBoundingClientRect()
      reserve += rect.height + Math.max(0, rect.top - node.getBoundingClientRect().bottom)
    }
    const parent: HTMLElement | null = node.parentElement
    if (parent && parent !== box && parent.matches('.panel,.form-card,.t-card__body')) {
      reserve += (parseFloat(getComputedStyle(parent).paddingBottom) || 0) + 1
    }
    node = parent
  }
  return { width: bounds.width, room: room - reserve, capacity: base - reserve }
}

/**
 * 筛选换行、侧栏动画、底栏变高、字体变化都可能改变剩余空间。
 * 只观察当前页相关的外框与同级控件，隐藏的标签页停止测量。
 */
export function useViewportRoom(
  element: () => HTMLElement | undefined | null,
  measure: (el: HTMLElement, space: ReturnType<typeof viewportRoom>) => void,
) {
  let active = false
  let scheduled: number | undefined
  let observer: ResizeObserver | undefined
  let structure: MutationObserver | undefined
  let watched = new Set<Element>()

  function schedule() {
    if (!active || scheduled !== undefined) return
    scheduled = window.requestAnimationFrame(() => {
      scheduled = undefined
      const root = element()
      if (!root?.isConnected) return
      const targets = new Set<Element>()
      const top = root.closest('.workspace-main')?.querySelector('.workspace-top')
      if (top) targets.add(top)
      let item: HTMLElement | null = root
      while (item) {
        targets.add(item)
        const parent: HTMLElement | null = item.parentElement
        if (!parent || parent.matches('html,body')) break
        for (const child of parent.children) targets.add(child)
        if (parent.matches('.t-dialog,.workspace-page,main')) {
          targets.add(parent)
          break
        }
        item = parent
      }
      for (const target of watched) if (!targets.has(target)) observer?.unobserve(target)
      for (const target of targets) if (!watched.has(target)) observer?.observe(target)
      watched = targets
      if (root.getClientRects().length) measure(root, viewportRoom(root))
    })
  }

  function start() {
    if (active) return
    active = true
    if (typeof ResizeObserver !== 'undefined') observer = new ResizeObserver(schedule)
    const el = element()
    // v-if 插入错误提示、动态分页和弹窗脚部时也要重算。
    if (el && typeof MutationObserver !== 'undefined') {
      structure = new MutationObserver(schedule)
      let node = el.parentElement
      while (node && !node.matches('body,html')) {
        structure.observe(node, { childList: true })
        if (node.matches('.t-dialog,.workspace-page,main')) break
        node = node.parentElement
      }
    }
    window.addEventListener('resize', schedule)
    window.visualViewport?.addEventListener('resize', schedule)
    document.fonts?.addEventListener('loadingdone', schedule)
    schedule()
  }
  function stop() {
    active = false
    observer?.disconnect()
    structure?.disconnect()
    watched.clear()
    window.removeEventListener('resize', schedule)
    window.visualViewport?.removeEventListener('resize', schedule)
    document.fonts?.removeEventListener('loadingdone', schedule)
    if (scheduled !== undefined) window.cancelAnimationFrame(scheduled)
    scheduled = undefined
  }

  onMounted(start)
  onUpdated(schedule)
  onActivated(start)
  onDeactivated(stop)
  onBeforeUnmount(stop)
  return schedule
}
