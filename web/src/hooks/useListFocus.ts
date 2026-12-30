import { useCycleList } from '@vueuse/core'
import { shallowRef } from 'vue'

/** 在可见选项间循环焦点。组件自身管理选中状态、层级与折展。 */
export function useListFocus() {
  const options = shallowRef<HTMLElement[]>([])
  const { state, next, prev, go } = useCycleList(options)
  return (event: KeyboardEvent, scope: HTMLElement | undefined, selector: string) => {
    if (!scope || !['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) return
    const rows = Array.from(scope.querySelectorAll<HTMLElement>(selector)).filter(item =>
      !item.closest('[inert], [aria-hidden=true], .t-tree__item--hidden') && item.getClientRects().length)
    if (!rows.length) return
    event.preventDefault()
    options.value = rows
    state.value = (event.target as Element).closest<HTMLElement>(selector) ?? rows[0]
    const target = event.key === 'Home' ? go(0) : event.key === 'End' ? go(-1) : event.key === 'ArrowUp' ? prev() : next()
    target.focus()
  }
}
