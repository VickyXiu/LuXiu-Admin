import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ElMessage, ElTooltip } from 'element-plus'
import { beforeEach, afterEach, expect, it, vi } from 'vitest'
import { h } from 'vue'
import TableActionIcon from '../src/components/TableActionIcon.vue'
import recordsCss from '../src/assets/styles/records.css?raw'
import RowActions from '../src/components/RowActions'
import { moreItem } from './rowActions'
import { useTableTools } from '../src/hooks/useTableTools'
import LogColumnSettings from '../src/components/LogColumnSettings.vue'
import { t } from '../src/modules/localization/locale'
import TableRightToolbar from '../src/components/TableRightToolbar.vue'
import { request, saveBlob } from '../src/utils/apiClient'
import { useSessionStore } from '../src/modules/identity/stores/sessionStore'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(),
  request: vi.fn(), saveBlob: vi.fn(),
}))

const columns = { code: 'common.code', phone: 'profile.phone' }
const toolsFor = (path = '/users') => useTableTools('t', path, columns, 'user.view')
beforeEach(() => {
  localStorage.clear()
  setActivePinia(createPinia())
  useSessionStore().t = { user: { id: '3' }, tenant: { id: '8' }, effectiveCodes: ['user.view'] }
})
afterEach(() => {
  localStorage.clear()
  vi.clearAllMocks()
  vi.restoreAllMocks()
})

it('列偏好按账号、租户、表格隔离，支持恢复默认', () => {
  const tools = toolsFor()
  tools.toggle('phone', false)
  expect(toolsFor().visible('phone')).toBe(false)
  expect(toolsFor('/depts').visible('phone')).toBe(true)
  const session = useSessionStore()
  session.t!.tenant.id = '9'
  expect(tools.visible('phone')).toBe(true)
  session.t!.tenant.id = '8'
  session.t!.user.id = '4'
  expect(tools.visible('phone')).toBe(true)
  session.t!.user.id = '3'
  expect(tools.visible('phone')).toBe(false)
  tools.reset()
  expect(toolsFor().visible('phone')).toBe(true)
})

it('表格工具栏使用前置图标，按钮文字随查询栏状态同步', async () => {
  const tools = toolsFor()
  const bar = mount(TableRightToolbar, { props: { tools } })
  const controls = bar.findAll('.tools-controls button')
  expect(controls).toHaveLength(4)
  for (const button of controls) {
    expect(button.get('.el-icon').element.nextElementSibling?.textContent?.trim()).toBe(button.attributes('aria-label'))
    expect(button.text()).toBeTruthy()
  }
  expect(controls[1].attributes('aria-label')).toBe(t('table.columns'))
  expect(controls[0].text()).toBe(t('table.hideFilters'))
  await controls[0].trigger('click')
  expect(controls[0].text()).toBe(t('table.showFilters'))
  expect(bar.text()).not.toContain(t('workspace.tableDensity'))
  expect(tools).not.toHaveProperty('density')
  expect(controls[2].text()).toBe(t('workspace.maximize'))
  await controls[2].trigger('click')
  expect(tools.fullscreen).toBe(true)
  window.dispatchEvent(new KeyboardEvent('keydown',{ key:'Escape' }))
  expect(tools.fullscreen).toBe(false)
  expect(controls[3].text()).toBe(t('common.refresh'))
  bar.unmount()

  const log = mount(LogColumnSettings, { props: { columns: tools.columns } })
  expect(log.get('button').text()).toBe(t('table.columns'))
  log.unmount()
})

it('折叠不丢筛选，刷新与导出分离，下载期间防连点并保持发起时的筛选快照', async () => {
  const tools = toolsFor()
  const filters = { keyword: 'me', departmentId: '7', positionId: '2', status: 'ENABLED' }
  const view = mount(TableRightToolbar, { props: { tools, filters, filename: 'People' } })
  const controls = view.findAll('.tools-controls button')
  await controls[0].trigger('click')
  expect(tools.showFilters).toBe(false)
  await controls.at(-1)!.trigger('click')
  expect(view.emitted('refresh')).toHaveLength(1)
  let resolve!: (data: Blob) => void
  vi.mocked(request).mockReturnValueOnce(new Promise(r => { resolve = r }))
  const download = view.get('.table-tools > button')
  await download.trigger('click')
  await download.trigger('click')
  expect(request).toHaveBeenCalledTimes(1)
  filters.keyword = 'new'
  expect(request).toHaveBeenCalledWith('/users/export', { query: { ...filters, keyword: 'me' }, blob: true })
  const blob = new Blob(['xlsx'])
  resolve(blob)
  await flushPromises()
  expect(saveBlob).toHaveBeenCalledWith(blob, 'People.xlsx')
  await controls[0].trigger('click')
  expect(filters.keyword).toBe('new')
  useSessionStore().t!.effectiveCodes = []
  await flushPromises()
  expect(view.find('.table-tools > button').exists()).toBe(false)
  view.unmount()
})

it('平台导出仅遵守现有管理权限，错误响应不保存为工作簿且可重试', async () => {
  const session = useSessionStore()
  session.p = { user: { id: '4' }, effectiveCodes: ['platform.tenants.view'] }
  const tools = useTableTools('p', '/tenant-settings/defaults', columns, 'settings.manage')
  const view = mount(TableRightToolbar, { props: { tools, filters: { keyword: 'email' } } })
  expect(tools.canExport).toBe(false)
  session.p.effectiveCodes = ['settings.manage']
  await flushPromises()
  const notify = vi.spyOn(ElMessage, 'error').mockImplementation(() => ({ close: vi.fn() }))
  vi.mocked(request).mockResolvedValueOnce(new Blob(['{}'], { type: 'application/json' }))
    .mockRejectedValueOnce(new Error('unavailable'))
  const button = view.get('.table-tools > button')
  for (let i = 0; i < 2; i++) {
    await button.trigger('click')
    await flushPromises()
    expect(button.attributes('disabled')).toBeUndefined()
  }
  expect(request).toHaveBeenLastCalledWith('/tenant-settings/defaults/export', { query: { keyword: 'email' }, blob: true })
  expect(notify).toHaveBeenCalledTimes(2)
  expect(saveBlob).not.toHaveBeenCalled()
  view.unmount()
})

it('pairs an icon-only action with a delayed tooltip and a disabled reason', async () => {
  const label = t('common.delete')
  const hint = t('departments.rootProtected')
  const view = mount(TableActionIcon, { props: { action: 'delete', label, disabled: true, hint } })
  const button = view.get('button')
  expect(button.attributes('aria-label')).toBe(label)
  expect(button.classes()).toContain('danger-action')
  expect(button.find('svg').exists()).toBe(true)
  expect(button.text()).toBe('')
  expect(view.getComponent(ElTooltip).props()).toMatchObject({
    content:hint, placement:'top', showAfter:150, enterable:false, hideAfter:0, popperClass:'table-action-hint',
  })
  expect(recordsCss).toMatch(/\.el-popper\.table-action-hint\s*\{\s*pointer-events:\s*none/)
  await button.trigger('click')
  expect(view.emitted('click')).toBeUndefined()
  await view.setProps({ disabled: false, hint: undefined })
  expect(view.getComponent(ElTooltip).props('content')).toBe(label)
  await button.trigger('click')
  expect(view.emitted('click')).toHaveLength(1)
  view.unmount()
})

it('keeps the first two actions visible and labels dropdown icons with destructive actions last', async () => {
  const pick = vi.fn()
  const view = mount(RowActions, { slots: { default: () => [
    h(TableActionIcon, { action: 'edit', label: t('common.edit') }),
    h(TableActionIcon, { action: 'add', label: t('menus.addChild') }),
    h(TableActionIcon, { action: 'delete', label: t('common.delete'), disabled: true }),
    h(TableActionIcon, { action: 'history', label: t('space.changes'), onClick: pick }),
  ] } })
  expect(view.findAll('button.el-button').map(btn => btn.attributes('aria-label')))
    .toEqual([t('common.edit'),t('menus.addChild'),t('table.more')])
  expect(view.findAll('button').every(btn => !btn.text() && btn.find('svg').exists())).toBe(true)
  const history = await moreItem(view,t('space.changes'))
  expect(history.find('svg').exists()).toBe(true)
  const items = history.element.parentElement!.querySelectorAll('[role="menuitem"]')
  expect(Array.from(items, item => item.textContent?.trim())).toEqual([t('space.changes'),t('common.delete')])
  expect(items[1].getAttribute('aria-disabled')).toBe('true')
  await history.trigger('click')
  expect(pick).toHaveBeenCalledOnce()
  view.unmount()
})
