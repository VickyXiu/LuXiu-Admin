import { useEventListener } from '@vueuse/core'

/** 由组件库管理弹层栈，长按 Escape 或结束输入法组字时不能连带关闭下一层。 */
export function useOverlayKeys() {
  useEventListener(document, 'keydown', event => {
    if (event.key !== 'Escape' || (!event.repeat && !event.isComposing)) return
    if (event.target instanceof Element && event.target.closest('.t-dialog, .t-popup, .t-drawer')) {
      event.stopPropagation()
    }
  }, { capture: true })
}
