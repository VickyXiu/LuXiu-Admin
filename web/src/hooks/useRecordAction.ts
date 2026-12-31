import { ref } from 'vue'
import { MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../components/confirmAction'
import { useRequestError } from './useRequestError'
import { t } from '../modules/configuration/composables/messageStore'
import { usePageGuard } from './workspaceState'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'
import { request, type Row } from '../utils/apiClient'

// 整条 PUT 需要原始字段，不能回写列表翻译、掩码或其他租户的数据。
export async function readStatusDetail(path: string, row: Row) {
  const session = useSessionStore()
  const epoch = session.epoch
  const detail = await request<Row>(path)
  if (session.epoch !== epoch || !row.id || detail.id !== row.id) throw new Error(t('workspace.denied'))
  return detail
}

export function useRecordAction() {
  const busy = ref(false)
  const showError = useRequestError()
  usePageGuard(() => false, () => busy.value)
  async function perform(action: () => Promise<void>, confirmation?: string) {
    if (busy.value) return
    busy.value = true
    try {
      if (confirmation) {
        try {
          await confirmAction(confirmation, t('form.confirm'), t('form.confirm'))
        } catch { return }
      }
      await action()
    } catch (e) { showError(e) }
    finally { busy.value = false }
  }
  function confirmUpdate(confirmation: string, update: () => Promise<unknown>, reload: () => Promise<unknown>) {
    const session = useSessionStore()
    const epoch = session.epoch
    return perform(async () => {
      if (epoch !== session.epoch) return
      await update()
      if (epoch !== session.epoch) return
      MessagePlugin.success(t('common.saved'))
      await reload()
    }, confirmation)
  }
  function toggleStatus(name: string, enabled: boolean, update: () => Promise<unknown>, reload: () => Promise<unknown>) {
    const action = t(enabled ? 'common.enable' : 'common.disable')
    return confirmUpdate(t('space.toggle', { name, action }), update, reload)
  }
  return { busy, perform, confirmUpdate, toggleStatus }
}
