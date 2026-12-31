import { defineComponent, ref } from 'vue'
import { enableAutoUnmount, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { MessagePlugin } from 'tdesign-vue-next'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { confirmAction } from '../src/components/confirmAction'
import { request } from '../src/utils/apiClient'
import { resetRequest, settingSource, useOverrides, type ResetResource } from '../src/modules/configuration/composables/useOverrides'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { t } from '../src/modules/configuration/composables/messageStore'

vi.mock('../src/components/confirmAction', () => ({ confirmAction: vi.fn() }))
vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(),
}))

const entry = {
  tenantId: '77', id: '8901234567890123456', code: 'en-US', businessType: 'NOTICE_APPROVAL',
  version: 7, isTenantOverridable: true, isOverridden: true, canReset: true, overriddenKeys: ['common.save'],
}
const endpoints: [ResetResource, string, string][] = [
  ['dict-items', 'dict.manage', '/dict-items/' + entry.id + '/reset'],
  ['parameters', 'settings.manage', '/parameters/' + entry.id + '/reset'],
  ['regions', 'settings.manage', '/regions/reset'],
  ['notification-rules', 'settings.manage', '/notification-rules/NOTICE_APPROVAL/reset'],
  ['notification-templates', 'settings.manage', '/notification-templates/' + entry.id + '/reset'],
  ['open-api/defaults', 'settings.manage', '/open-api/defaults/reset'],
  ['open-api/settings', 'settings.manage', '/open-api/settings/system.tenant.detail/reset'],
  ['languages', 'languages.manage', '/languages/' + entry.id + '/reset'],
  ['bundle', 'languages.manage', '/languages/en-US/bundle/reset'],
  ['report-datasets', 'datasets.manage', '/report-datasets/' + entry.id + '/reset'],
  ['audit/archive-settings', 'ops.manage', '/audit/archive-settings/reset'],
  ['ops/tasks', 'ops.manage', '/ops/tasks/' + entry.id + '/reset'],
  ['lang-texts', 'languages.manage', '/lang-texts/' + entry.id],
]
const company = (permission: string) => ({
  tenantId: '77', isSuperAdmin: false, tenant: { id: '77' }, permissions: [permission],
}) as Identity

enableAutoUnmount(afterEach)
beforeEach(() => {
  setActivePinia(createPinia())
  vi.mocked(confirmAction).mockReset().mockResolvedValue(undefined)
  vi.mocked(request).mockReset()
  vi.spyOn(MessagePlugin, 'success').mockImplementation(vi.fn())
})
afterEach(() => vi.restoreAllMocks())

function setup(permission: string) {
  const session = useSessionStore()
  session.current = company(permission)
  const busy = ref(false)
  const { vm } = mount(defineComponent({ setup: () => useOverrides(busy), render: () => null }))
  return { session, busy, vm }
}

it.each(endpoints)('%s confirms the effective setting and refreshes from its response without a request body', async (resource, permission, path) => {
  const { vm, session, busy } = setup(permission)
  const row = resource === 'open-api/settings' ? { ...entry, code: 'system.tenant.detail' } : entry
  const result = resource === 'regions' || resource === 'lang-texts' ? true : { ...row, isOverridden: false, canReset: false }
  vi.mocked(request).mockResolvedValue(result)
  const refresh = vi.fn()
  expect(vm.canReset(resource, row)).toBe(true)
  const pending = vm.restore(resource, row, refresh)
  expect(busy.value).toBe(true)
  expect(vm.canReset(resource, row)).toBe(false)
  await vm.restore(resource, row, refresh)
  await pending
  expect(confirmAction).toHaveBeenCalledTimes(1)
  expect(confirmAction).toHaveBeenCalledWith(t(resource === 'regions' ? 'regions.confirmReset' : 'settings.confirmReset'),
    t('workspace.reset'), t('workspace.reset'))
  expect(vi.mocked(request).mock.calls).toEqual([[path, {
    method: resource === 'lang-texts' ? 'DELETE' : 'POST',
    ...(resource === 'bundle' && { query: { version: entry.version } }),
  }]])
  expect(refresh.mock.calls).toEqual([[result]])
  expect(busy.value).toBe(false)
  expect(vm.canReset(resource, { ...row, tenantId: '0', isOverridden: false, canReset: false })).toBe(false)
  session.current = company('settings.view')
  expect(vm.canReset(resource, row)).toBe(false)
  session.current = { ...company(permission), tenantId: '0', isSuperAdmin: true }
  expect(vm.canReset(resource, row)).toBe(false)
})

it('only resets changed language keys using the draft version and the replacement snapshot', async () => {
  const { vm } = setup('languages.manage')
  const draft = { ...entry, isOverridden: false }
  const refresh = vi.fn()
  expect(vm.canReset('bundle', draft)).toBe(true)
  expect(vm.canReset('bundle', draft, 'common.cancel')).toBe(false)
  expect(vm.canReset('bundle', { ...draft, canReset: false }, 'common.save')).toBe(false)
  await vm.restore('bundle', draft, refresh, 'common.cancel')
  expect(confirmAction).not.toHaveBeenCalled()
  const fresh = { ...draft, version: 8, overriddenKeys: [] }
  vi.mocked(request).mockResolvedValueOnce(fresh)
  await vm.restore('bundle', draft, refresh, 'common.save')
  expect(request).toHaveBeenCalledWith('/languages/en-US/bundle/reset', { method: 'POST', query: { version: 7, key: 'common.save' } })
  expect(refresh).toHaveBeenCalledWith(fresh)
  expect(vm.canReset('bundle', fresh, 'common.save')).toBe(false)
  expect(resetRequest('bundle', { ...draft, version: undefined })).toBeUndefined()
})

it('guards read-only dictionaries, non-overridable parameters, missing IDs and stale confirmations', async () => {
  const { vm, session, busy } = setup('dict.manage')
  const refresh = vi.fn()
  expect(vm.canReset('dict-items', { ...entry, source: 'ENUM' })).toBe(false)
  expect(vm.canReset('dict-items', { ...entry, id: undefined })).toBe(false)
  expect(vm.canReset('dict-items', { ...entry, isOverridden: false })).toBe(false)
  session.current = company('settings.manage')
  expect(vm.canReset('parameters', { ...entry, isTenantOverridable: false })).toBe(false)
  expect(vm.canReset('regions', { tenantId: '12' })).toBe(false)
  vi.mocked(confirmAction).mockRejectedValueOnce(new Error('cancel'))
  await vm.restore('parameters', entry, refresh)
  expect(busy.value).toBe(false)
  const pending = vm.restore('parameters', entry, refresh)
  session.epoch++
  await pending
  expect(request).not.toHaveBeenCalled()
  expect(refresh).not.toHaveBeenCalled()
  expect(busy.value).toBe(false)
})

it('labels effective entries using their source and override flags', () => {
  expect(settingSource({ tenantId: '0' })).toBe(t('space.sysFlag'))
  expect(settingSource({ source: 'SYSTEM' })).toBe(t('space.sysFlag'))
  expect(settingSource({ source: 'BUILT_IN' })).toBe(t('space.sysFlag'))
  expect(settingSource({ source: 'ENUM' })).toBe(t('dictionary.enumReadOnly'))
  expect(settingSource({ source: 'TENANT' })).toBe(t('settings.private'))
  expect(settingSource({ ...entry, source: 'TENANT' })).toBe(t('settings.isOverridden'))
})
