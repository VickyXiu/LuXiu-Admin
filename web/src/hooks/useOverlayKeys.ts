import { onMounted, onBeforeUnmount } from 'vue'

/**
 * Element 的搜索下拉即使已经合起也会吞掉 Escape。
 * 有检索词或面板展开时先由组件自行处理，下一次才请求所属弹层按自身关闭规则退出。
 */
export function useOverlayKeys() {
  function handle(event: KeyboardEvent) {
    if (event.key !== 'Escape' || event.defaultPrevented || event.isComposing || event.repeat) return
    const input = event.target
    if (!(input instanceof HTMLInputElement) || !input.closest('.el-select') ||
        input.getAttribute('aria-expanded') !== 'false' || input.value) return
    const dialog = input.closest<HTMLElement>('.el-dialog')
    const close = dialog?.querySelector<HTMLButtonElement>(':scope > header .el-dialog__headerbtn:enabled')
    if (!close) return
    event.preventDefault()
    event.stopPropagation()
    close.click()
  }
  onMounted(() => document.addEventListener('keydown', handle, true))
  onBeforeUnmount(() => document.removeEventListener('keydown', handle, true))
}
