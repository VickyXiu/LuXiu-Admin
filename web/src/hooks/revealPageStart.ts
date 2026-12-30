const workspaceScroll = '[data-workspace-scroll]'
const region = '.t-dialog__body,[data-scroll-region],.workspace-page:has(.table-maximized)'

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
  const host = box ?? table.closest<HTMLElement>(workspaceScroll)
  if (host) host.scrollTop += delta
  else window.scrollBy({ top: delta, behavior: 'instant' })
  if (pager.querySelector(':focus-visible')) {
    table.tabIndex = -1
    table.focus({ preventScroll: true })
  }
}
