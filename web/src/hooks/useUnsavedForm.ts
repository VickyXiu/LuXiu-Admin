/** 组合函数 --> 统一表单放弃修改的确认和离开页面的保护。 */
import { inject } from 'vue'
import { useEventListener } from '@vueuse/core'
import { matchedRouteKey, onBeforeRouteLeave, onBeforeRouteUpdate } from 'vue-router'
import { ElMessageBox } from 'element-plus'
import { t } from '../modules/localization/locale'
import { usePageGuard } from './workspaceState'

/**
 * 判断表单是否可关闭或离开。用户取消时继续保留现有草稿。
 * @param dirty 表单存在未提交的修改
 * @param pending 正在等待服务端确认保存结果
 * @returns 用户可以离开表单时为 true
 */
export async function confirmFormClose(dirty: boolean, pending: boolean) {
  if (pending) return false
  if (!dirty) return true
  try {
    await ElMessageBox.confirm(t('workspace.unsavedHint'), t('workspace.unsaved'), {
      confirmButtonClass: 'box-delete', confirmButtonText: t('workspace.discard'),
      cancelButtonClass: 'box-edit', cancelButtonText: t('workspace.edit'),
      type: 'warning',
    })
    return true
  } catch {
    return false
  }
}

/** 浏览器只允许显示原生离开提示。工作台统一汇总所有页签，独立页面自行注册。 */
export function useBeforeUnload(blocked: () => boolean) {
  useEventListener(window, 'beforeunload', event => {
    if (!blocked()) return
    event.preventDefault()
    event.returnValue = ''
  })
}

/** 弹窗的所有关闭入口共用同一个确认。工作台接管路由和页签，避免重复询问。 */
export function useUnsavedForm(dirty: () => boolean, pending: () => boolean) {
  let confirming = false
  async function canClose() {
    if (confirming || pending()) return false
    if (!dirty()) return true
    confirming = true
    try { return await confirmFormClose(true, false) && !pending() }
    finally { confirming = false }
  }

  if (!usePageGuard(dirty, () => pending() || confirming)) {
    if (inject(matchedRouteKey, null)?.value) {
      onBeforeRouteLeave(canClose)
      onBeforeRouteUpdate((to, from) => to.fullPath === from.fullPath || canClose())
    }
    useBeforeUnload(() => dirty() || pending())
  }
  return canClose
}
