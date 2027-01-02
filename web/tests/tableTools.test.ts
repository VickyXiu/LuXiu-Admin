import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { MessagePlugin, Tooltip } from 'tdesign-vue-next'
import { beforeEach, afterEach, expect, it, vi } from 'vitest'
import { h, ref } from 'vue'
import { PageDialog } from '../src/components/PageOverlays'
import TableActionIcon from '../src/components/TableActionIcon.vue'
import recordsCss from '../src/assets/styles/records.css?raw'
import RowActions from '../src/components/RowActions'
import { moreItem } from './rowActions'
import { useTableTools } from '../src/hooks/useTableTools'
import LogColumnSettings from '../src/components/LogColumnSettings.vue'
import { t } from '../src/modules/configuration/composables/localeStore'
import TableRightToolbar from '../src/components/TableRightToolbar.vue'
import { request, saveBlob } from '../src/utils/apiClient'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(),
  request: vi.fn(), saveBlob: vi.fn(),
}))

const columns = { code: 'common.code', phone: 'profile.phone' }
const toolsFor = (path = '/users') => useTableTools(path, columns, 'user.view')
function signIn(userId:string, tenantId:string, permissions:string[], isSystem=false) {
  useSessionStore().current = {userId,tenantId,isSuperAdmin:isSystem,tenant:{id:tenantId},permissions} as Identity
}
beforeEach(() => {
  localStorage.clear()
  setActivePinia(createPinia())
  signIn('3','8',['user.view'])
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
  expect(toolsFor('/orgs').visible('phone')).toBe(true)
  signIn('3','9',['user.view'])
  expect(tools.visible('phone')).toBe(true)
  signIn('4','8',['user.view'])
  expect(tools.visible('phone')).toBe(true)
  signIn('3','8',['user.view'])
  expect(tools.visible('phone')).toBe(false)
  tools.reset()
  expect(toolsFor().visible('phone')).toBe(true)
})

it('drops export permissions and cached columns when there is no current account',()=>{
  const tools=toolsFor()
  tools.toggle('phone',false)
  expect(tools.canExport).toBe(true)
  expect(localStorage.getItem('luxiu:table-columns:["3","8","/users"]')).not.toBeNull()
  useSessionStore().clear()
  expect(tools.canExport).toBe(false)
  expect(tools.visible('phone')).toBe(true)
  tools.toggle('code',false)
  signIn('3','8',['user.view'])
  expect(tools.visible('code')).toBe(true)
  expect(tools.visible('phone')).toBe(false)
})

it('表格工具栏使用前置图标，按钮文字随查询栏状态同步', async () => {
  const tools = toolsFor()
  const bar = mount(TableRightToolbar, { props: { tools } })
  const controls = bar.findAll('.tools-controls button')
  expect(controls).toHaveLength(4)
  for (const button of controls) {
    expect(button.get('.t-icon').element.nextElementSibling?.textContent?.trim()).toBe(button.attributes('aria-label'))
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
  signIn('3','8',[])
  await flushPromises()
  expect(view.find('.table-tools > button').exists()).toBe(false)
  view.unmount()
})

it('平台导出仅遵守现有管理权限，错误响应不保存为工作簿且可重试', async () => {
  signIn('4','0',['system.tenants.view'],true)
  const tools = useTableTools('/tenant-settings/defaults', columns, 'settings.manage')
  const view = mount(TableRightToolbar, { props: { tools, filters: { keyword: 'email' } } })
  expect(tools.canExport).toBe(false)
  signIn('4','1',['settings.manage'],true)
  await flushPromises()
  const notify = vi.spyOn(MessagePlugin, 'error').mockImplementation(async () => ({ close: vi.fn() }))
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

it('contains the previous table header width before the card layout updates',()=>{
  expect(recordsCss).toMatch(/\.responsive-table \.t-table__header\s*\{[^}]*contain:\s*paint/)
})

it('pairs an icon-only action with a delayed tooltip and a disabled reason', async () => {
  const label = t('common.delete')
  const hint = t('departments.rootProtected')
  const view = mount(TableActionIcon, { props: { action: 'delete', label, disabled: true, hint } })
  const button = view.get('button')
  expect(button.attributes('aria-label')).toBe(label)
  expect(button.classes()).toContain('danger-action')
  expect(button.find('svg').exists()).toBe(true)
  expect(button.get('.sr-only').text()).toBe(label)
  expect(recordsCss).toMatch(/\.table-action\.t-button[^{}]+\.t-button__text[^{}]*\{\s*margin-inline-start:\s*0\b/)
  expect(view.getComponent(Tooltip).props()).toMatchObject({
    content:hint, popperOptions:{ strategy:'fixed' }, placement:'top', delay:150, duration:0, overlayClassName:'table-action-hint',
  })
  expect(recordsCss).toMatch(/\.t-popup\.table-action-hint\s*\{\s*pointer-events:\s*none/)
  await button.trigger('click')
  expect(view.emitted('click')).toBeUndefined()
  await view.setProps({ disabled: false, hint: undefined })
  expect(view.getComponent(Tooltip).props('content')).toBe(label)
  await button.trigger('click')
  expect(view.emitted('click')).toHaveLength(1)
  view.unmount()
})

it('抑制行操作触发弹窗前排队的提示，仅在下一次移入后允许重新显示', async () => {
  const view = mount(TableActionIcon, { attachTo:document.body, props:{ action:'edit', label:t('common.edit') } })
  const tip = view.getComponent(Tooltip)
  const trigger = view.get('.table-action-wrap')
  vi.spyOn(trigger.element, 'getBoundingClientRect').mockReturnValue(new DOMRect(120, 80, 28, 28))
  const requestShow = () => tip.props('onVisibleChange')!(true, { trigger:'trigger-element-hover' })
  await trigger.trigger('pointerenter')
  requestShow()
  await flushPromises()
  expect(tip.props('visible')).toBe(true)
  const layer = document.getElementsByClassName(String(tip.props('overlayInnerClassName')))[0]?.closest<HTMLElement>('.table-action-hint')
  expect(layer?.hidden).toBe(false)
  const button = view.get('button').element
  button.focus()
  button.dispatchEvent(new Event('pointerdown',{bubbles:true}))
  // 不能等 Vue 更新或过渡结束，弹窗出现前的首个合成帧也必须无旧提示。
  expect(layer?.hidden).toBe(true)
  expect(document.activeElement).not.toBe(button)
  let hiddenAtClick = false
  button.addEventListener('click', () => { hiddenAtClick = !!layer?.hidden }, { once:true })
  button.click()
  expect(hiddenAtClick).toBe(true)
  await flushPromises()
  expect(tip.props('visible')).toBe(false)
  requestShow()
  await flushPromises()
  expect(tip.props('visible')).toBe(false)
  await trigger.trigger('pointerenter')
  requestShow()
  await flushPromises()
  expect(tip.props('visible')).toBe(true)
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
  expect(view.findAll('button.t-button').map(btn => btn.attributes('aria-label')))
    .toEqual([t('common.edit'),t('menus.addChild'),t('table.more')])
  expect(view.findAll('button').every(btn => btn.text() === btn.attributes('aria-label') && btn.find('svg').exists())).toBe(true)
  const more = view.findAllComponents(Tooltip).find(tip=>tip.props('content')===t('table.more'))
  expect(more?.props('popperOptions')).toMatchObject({ strategy: 'fixed' })
  const history = await moreItem(view,t('space.changes'))
  expect(history.find('svg').exists()).toBe(true)
  const items = (history.element as HTMLElement).closest('.t-dropdown')!.querySelectorAll('.t-dropdown__item')
  expect(Array.from(items, item => item.textContent?.trim())).toEqual([t('space.changes'),t('common.delete')])
  expect(Array.from(items).every(item => (item as HTMLElement).style.maxWidth === 'var(--lx-dropdown-width)')).toBe(true)
  expect(items[1].classList.contains('t-dropdown__item--disabled')).toBe(true)
  await history.trigger('click')
  expect(pick).toHaveBeenCalledOnce()
  view.unmount()
})

it('honors explicit per-user columns and restores the initial hidden set on reset', () => {
  const create = () => useTableTools('/files',{visibility:'wave.visibility',sha256:'settings.hash'},undefined,['sha256'])
  const tools = create()
  expect(tools.visibleIds).toEqual(['visibility'])
  tools.toggle('sha256',true)
  const restored = create()
  expect(restored.visibleIds).toEqual(['visibility','sha256'])
  restored.reset()
  expect(restored.visibleIds).toEqual(['visibility'])
})

it('withdraws the row menu before the dialog callback, including while the popup leaves', async () => {
  const style = document.createElement('style')
  style.textContent = recordsCss
  document.head.append(style)
  const opened = ref(false)
  const snapshots: boolean[] = []
  const show = (event: MouseEvent) => {
    const popup = (event.target as Element).closest<HTMLElement>('.record-menu')!
    snapshots.push(!popup.isConnected || getComputedStyle(popup).display === 'none')
    opened.value = true
  }
  const view = mount({
    render: () => h('div', [
      h(RowActions, {}, { default: () => (['edit','add','history','delete'] as const).map(action =>
        h(TableActionIcon, { action, label:action, onClick:show })) }),
      h(PageDialog, { modelValue:opened.value, title:'History' }, () => 'History'),
    ]),
  }, { attachTo:document.body, global:{ stubs:{ transition:false } } })
  try {
    const history = await moreItem(view,'history')
    const popup = history.element.closest('.record-menu')!
    expect(getComputedStyle(popup).display).not.toBe('none')
    await history.trigger('click')
    expect(snapshots).toEqual([true])
    await flushPromises()
    expect(document.querySelector('.t-dialog__mask:not(.t-is-hidden)')).toBeTruthy()
    if (popup.isConnected) {
      expect(getComputedStyle(popup).display).toBe('none')
      expect(getComputedStyle(popup).pointerEvents).toBe('none')
    }
    opened.value = false
    await vi.waitFor(() => expect(popup.isConnected).toBe(false))
    const next = await moreItem(view,'history')
    expect(getComputedStyle(next.element.closest('.record-menu')!).display).not.toBe('none')
  } finally { view.unmount(); style.remove() }
})
