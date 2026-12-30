import { onBeforeUnmount } from 'vue'
import { MessagePlugin } from 'tdesign-vue-next'
import { displayError } from '../utils/apiClient'

/** 请求可能晚于页面返回。取消操作或页面已卸载时，不向后续页面发送提示。 */
export function useRequestError() {
  let active = true
  onBeforeUnmount(() => { active = false })
  return (error: unknown) => {
    if (!active || !(error instanceof Error)) return
    const message = displayError(error)
    if (message) MessagePlugin.error(message)
  }
}
