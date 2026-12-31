import type { Ref } from 'vue'
import { MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { useRequestError } from '../../../hooks/useRequestError'
import { request } from '../../../utils/apiClient'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from './messageStore'

interface Effective {
  id?: string | null
  tenantId?: string
  source?: string | null
  isOverridden?: boolean
  canReset?: boolean
  isTenantOverridable?: boolean
  isEnum?: boolean
  code?: string | null
  businessType?: string | null
  version?: number
  overriddenKeys?: readonly string[] | null
}

const permissions = {
  'dict-items': 'dict.manage', parameters: 'settings.manage', regions: 'settings.manage',
  languages: 'languages.manage', bundle: 'languages.manage', 'lang-texts': 'languages.manage',
  'notification-rules': 'settings.manage', 'notification-templates': 'settings.manage',
  'report-datasets': 'datasets.manage', 'open-api/settings': 'settings.manage',
  'open-api/defaults': 'settings.manage', 'audit/archive-settings': 'ops.manage', 'ops/tasks': 'ops.manage',
} as const
export type ResetResource = keyof typeof permissions

export function settingSource(row: Effective) {
  if (row.isEnum || row.source === 'ENUM') return t('dictionary.enumReadOnly')
  if (row.isOverridden) return t('settings.isOverridden')
  if (row.tenantId && row.tenantId !== '0' || row.source === 'TENANT') return t('settings.private')
  return t('space.sysFlag')
}

// 恢复以生效记录的稳定标识为准，只有语言包需要同时提交草稿版本。
export function resetRequest(resource: ResetResource, row: Effective, key?: string) {
  if (resource === 'regions' || resource === 'open-api/defaults' || resource === 'audit/archive-settings') {
    return { path: '/' + resource + '/reset', method: 'POST' as const }
  }
  const id = resource === 'notification-rules' ? row.businessType
    : resource === 'open-api/settings' || resource === 'bundle' ? row.code : row.id
  if (!id) return
  const value = encodeURIComponent(id)
  if (resource === 'bundle') {
    if (row.version == null || (key !== undefined && (!key || !row.overriddenKeys?.includes(key)))) return
    return { path: '/languages/' + value + '/bundle/reset', method: 'POST' as const,
      query: { version: row.version, ...(key !== undefined && { key }) } }
  }
  if (resource === 'lang-texts') return { path: '/lang-texts/' + value, method: 'DELETE' as const }
  return { path: '/' + resource + '/' + value + '/reset', method: 'POST' as const }
}

export function useOverrides(busy: Ref<boolean>) {
  const session = useSessionStore()
  const showError = useRequestError()
  function eligible(resource: ResetResource, row?: Effective, key?: string) {
    if (!row || !session.current || session.isSystem || !session.allowed(permissions[resource])) return false
    if (resource === 'regions') return row.tenantId === session.current.tenantId
    if (!row.canReset || (resource !== 'bundle' && !row.isOverridden)) return false
    if (resource === 'dict-items' && (row.isEnum || row.source === 'ENUM')) return false
    if (resource === 'parameters' && !row.isTenantOverridable) return false
    return !!resetRequest(resource, row, key)
  }
  function canReset(resource: ResetResource, row?: Effective, key?: string) {
    return !busy.value && eligible(resource, row, key)
  }
  async function restore<T = unknown>(resource: ResetResource, row: Effective | undefined,
    refresh: (result: T) => unknown, key?: string) {
    if (!row || !canReset(resource, row, key)) return
    const action = resetRequest(resource, row, key)
    if (!action) return
    const epoch = session.epoch
    busy.value = true
    try {
      try {
        await confirmAction(t(resource === 'regions' ? 'regions.confirmReset' : 'settings.confirmReset'),
          t('workspace.reset'), t('workspace.reset'))
      } catch { return }
      if (epoch !== session.epoch || !eligible(resource, row, key)) return
      const { path, ...options } = action
      const result = await request<T>(path, options)
      if (epoch !== session.epoch) return
      await refresh(result)
      if (epoch === session.epoch) MessagePlugin.success(t('common.saved'))
    } catch (error) { showError(error) }
    finally { busy.value = false }
  }
  return { canReset, restore }
}
