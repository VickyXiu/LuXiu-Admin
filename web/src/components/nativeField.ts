import type { DirectiveBinding } from 'vue'

// TDesign forwards these attributes to the wrapper. Preserve native form validation and label targeting.
export function vNativeField(root:HTMLElement, { value, oldValue }:DirectiveBinding<string | undefined>) {
  const input = root.querySelector<HTMLInputElement | HTMLTextAreaElement>('input, textarea')
  if (!input) return
  if (value) input.id = value
  else if (oldValue && input.id === oldValue) input.removeAttribute('id')
  input.required = root.hasAttribute('required') && root.getAttribute('required') !== 'false'
  if (input instanceof HTMLInputElement && root.getAttribute('inputmode') === 'email') input.type = 'email'
  for (const key of ['aria-label','aria-required','aria-invalid','aria-describedby','inputmode']) {
    const attr = root.getAttribute(key)
    if (attr == null) input.removeAttribute(key)
    else input.setAttribute(key,attr)
  }
}

const errorInset = 20

/** 字段和错误渲染后只滚动所属弹窗。富文本等超高字段优先保证完整错误可见。 */
export function revealInvalidField(field?: HTMLElement | null) {
  if (!field) return
  const item = field.closest<HTMLElement>('.t-form__item') ?? field
  const message = item.querySelector<HTMLElement>('.field-error:not(.form-feedback-leave-active), .t-form-item-tips, .t-form__controls > .t-input__extra')
    ?? item.querySelector<HTMLElement>('[role=alert]:not(.form-feedback-leave-active)') ?? item
  const target = item.querySelector<HTMLElement>('[contenteditable="true"]')
    ?? item.querySelector<HTMLElement>('textarea:enabled, input:enabled:not([type=hidden]), [role=switch]:not([disabled])')
    ?? item.querySelector<HTMLElement>('button:enabled') ?? message
  if (target === message) target.tabIndex = -1
  target.focus({ preventScroll:true })

  const body = item.closest<HTMLElement>('.t-dialog__body')
  if (!body) {
    item.scrollIntoView?.({ block:'center', inline:'nearest', behavior:'instant' })
    return
  }
  scrollIfClipped(body, item, message, 'start')
}

function scrollIfClipped(body: HTMLElement, item: Element, message: Element, align: 'start' | 'nearest') {
  const viewport = body.getBoundingClientRect()
  const bounds = item.getBoundingClientRect()
  const error = message.getBoundingClientRect()
  const top = Math.min(bounds.top, error.top)
  const bottom = Math.max(bounds.bottom, error.bottom)
  if (top >= viewport.top && bottom <= viewport.bottom) return
  let offset = top - viewport.top - errorInset
  if (bottom - top > viewport.height - 2 * errorInset) {
    offset = Math.min(error.top - viewport.top - errorInset, error.bottom - viewport.bottom + errorInset)
  } else if (align === 'nearest' && top >= viewport.top) {
    offset = bottom - viewport.bottom + errorInset
  }
  body.scrollTop = Math.max(0, body.scrollTop + offset)
}

/** 前一项提示收起或当前提示展开后，复核焦点所在字段的上下边界，不重新聚焦。 */
export function keepErrorVisible(message: Element) {
  const item = message.closest('.field-label') ?? message
  if (!item.contains(document.activeElement)) return
  const body = item.closest<HTMLElement>('.t-dialog__body')
  if (body) scrollIfClipped(body, item, message, 'nearest')
}
