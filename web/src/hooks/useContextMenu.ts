import { arrow, autoUpdate, flip, offset, shift, size, useFloating, type ReferenceElement } from '@floating-ui/vue'
import { onClickOutside, onKeyStroke, onLongPress, useEventListener } from '@vueuse/core'
import { computed, onDeactivated, shallowRef, watch, type Ref } from 'vue'
import { useListFocus } from './useListFocus'

/** 右键与长按使用指针坐标，键盘调用时以实际按钮为锚点。 */
export function useContextMenu<T>(owner: Ref<HTMLElement | undefined>, selector: string, resolve: (button: HTMLElement) => T | undefined) {
  const target = shallowRef<T>()
  const anchor = shallowRef<HTMLElement>()
  const reference = shallowRef<ReferenceElement>()
  const popup = shallowRef<HTMLElement>()
  const tip = shallowRef<HTMLElement>()
  const focusRow = useListFocus()
  const { placement, floatingStyles, middlewareData, isPositioned } = useFloating(reference, popup, {
    open: computed(() => target.value !== undefined), strategy: 'fixed', transform: false, whileElementsMounted: autoUpdate,
    placement: computed(() => reference.value === anchor.value ? 'right-start' : 'bottom-start'),
    middleware: [
      offset(8), flip({ padding: 8 }), shift({ padding: 8 }),
      size({ padding: 8, apply({ availableHeight, elements }) {
        elements.floating.style.setProperty('--menu-limit', Math.max(0, availableHeight - 2) + 'px')
      } }),
      arrow({ element: tip, padding: 8 }),
    ],
  })
  const menuProps = computed(() => ({
    'data-side': placement.value.split('-')[0],
    style: { ...floatingStyles.value, visibility: isPositioned.value ? 'visible' as const : 'hidden' as const,
      '--tip': (middlewareData.value.arrow?.x ?? middlewareData.value.arrow?.y ?? 0) + 'px' },
  }))

  function dismiss(refocus = false) {
    target.value = undefined
    if (refocus) anchor.value?.focus({ preventScroll: true })
    anchor.value = undefined
    reference.value = undefined
  }

  function open(item: T, button: HTMLElement, event?: MouseEvent) {
    anchor.value = button
    const x = event?.clientX ?? 0, y = event?.clientY ?? 0
    reference.value = x || y
      ? { contextElement: button, getBoundingClientRect: () => new DOMRect(x, y, 0, 0) }
      : button
    target.value = item
  }

  // 浮层完成定位前 visibility 为 hidden，提前聚焦会被浏览器忽略。
  watch([isPositioned, popup, target], ([ready, panel, item]) => {
    if (ready && item !== undefined) panel?.querySelector<HTMLButtonElement>('button:enabled')?.focus({ preventScroll: true })
  }, { flush:'post' })

  function menuKeys(event: KeyboardEvent) {
    if (event.key === 'Tab') dismiss(true)
    else focusRow(event, popup.value, 'button:enabled')
  }

  let held: HTMLElement | undefined
  useEventListener(owner, 'pointerdown', () => { held = undefined })
  onLongPress(owner, event => {
    if (event.pointerType === 'mouse' || !(event.target instanceof Element)) return
    const button = event.target.closest<HTMLElement>(selector)
    if (!button || !owner.value?.contains(button)) return
    const item = resolve(button)
    if (item === undefined) return
    held = button
    open(item, button, event)
  }, { delay: 500, distanceThreshold: 8 })
  useEventListener(owner, 'click', event => {
    if (!held?.contains(event.target as Node)) return
    held = undefined
    event.preventDefault()
    event.stopImmediatePropagation()
  }, { capture: true })
  onClickOutside(popup, () => dismiss(), { ignore: [anchor] })
  onKeyStroke('Escape', event => {
    if (target.value === undefined) return
    event.preventDefault()
    dismiss(true)
  }, { target: document })
  useEventListener(document, 'focusin', event => {
    if (popup.value && !popup.value.contains(event.target as Node)) dismiss()
  })
  useEventListener(window, 'resize', () => dismiss())
  useEventListener(window.visualViewport, 'resize', () => dismiss())
  onDeactivated(() => dismiss())
  return { target, popup, tip, menuProps, open, dismiss, menuKeys }
}
