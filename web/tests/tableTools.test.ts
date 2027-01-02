import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import tableCss from 'tdesign-vue-next/es/table/style/index.css?raw'
import { compileStyle, parse } from 'vue/compiler-sfc'
import choicesSource from '../src/modules/configuration/components/MenuChoices.vue?raw'
import accountSource from '../src/modules/organization/components/RecordEditorGroups.vue?raw'
import grantsSource from '../src/modules/tenancy/components/FeatureGrants.vue?raw'
import { MessagePlugin, Table, Tooltip } from 'tdesign-vue-next'
import { beforeEach, afterEach, expect, it, vi } from 'vitest'
import { h, nextTick, ref } from 'vue'
import AdaptiveTable, { RecordColumn } from '../src/components/AdaptiveTable'
import { PageDialog } from '../src/components/PageOverlays'
import TableActionIcon from '../src/components/TableActionIcon.vue'
import recordsCss from '../src/assets/styles/records.css?raw'
import tokensCss from '../src/assets/styles/tokens.css?raw'
import workspaceCss from '../src/layout/workspace.css?raw'
import { tableStripeKey } from '../src/hooks/workspaceState'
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

it('keeps dictionary and feature tabs and the dialog pager above grant tables and frozen columns',()=>{
  const sheet = document.createElement('style')
  const scoped = (source:string) => compileStyle({
    id:'data-v-sticky',filename:'editor.vue',scoped:true,source:parse(source).descriptor.styles[0].content,
  }).code
  sheet.textContent=[tableCss,recordsCss,...[choicesSource,accountSource,grantsSource].map(scoped)].join('\n')
  const dialog=document.createElement('div')
  dialog.className='page-dialog'
  dialog.innerHTML=`<div class="t-dialog__body">
    <div data-v-sticky class="account-tabs t-tabs"><div class="t-tabs__header"></div></div>
    <div data-v-sticky class="grant-tabs t-tabs"><div class="t-tabs__header"></div></div>
    <div data-v-sticky class="choices t-table"><table><thead class="t-table__header"><tr><th>Menu</th></tr></thead></table></div>
    <div class="pager"></div>
  </div>`
  document.head.append(sheet)
  document.body.append(dialog)
  try {
    const css=(selector:string)=>getComputedStyle(dialog.querySelector(selector)!)
    const layers=getComputedStyle(document.documentElement)
    const header=css('.choices thead')
    expect(header.position).toBe('sticky')
    expect(header.zIndex).toBe(layers.getPropertyValue('--layer-table-header').trim())
    for(const selector of ['.account-tabs .t-tabs__header','.grant-tabs .t-tabs__header','.pager']) {
      const current=css(selector)
      expect(current.position,selector).toBe('sticky')
      expect(Number(current.zIndex),selector).toBeGreaterThan(Number(header.zIndex))
      expect(Number(current.zIndex),selector).toBeGreaterThan(Number(layers.getPropertyValue('--layer-table-corner')))
    }
  } finally { dialog.remove(); sheet.remove() }
})

it.each([false,true])('keeps sticky headers above scrolling fixed actions, with one header surface (stripe=%s)',async stripe=>{
  const sheet = document.createElement('style')
  sheet.textContent = tableCss + '\n' + recordsCss
  document.head.append(sheet)
  const view = mount(Table,{attachTo:document.body, attrs:{class:'responsive-table'}, props:{
    resizable:true,stripe,rowKey:'id',data:[{id:'1',title:'Menu'}],
    columns:[{colKey:'id',title:'ID',fixed:'left'},{colKey:'title',title:'Menu'},{colKey:'actions',title:'Actions',fixed:'right',className:'operation-column',
      cell:()=>h('button','Edit')}],
  }})
  try {
    await vi.waitFor(()=>expect(view.find('td.operation-column.t-table__cell--fixed-right').exists()).toBe(true))
    const css = (selector:string) => getComputedStyle(view.get(selector).element)
    const header = css('thead.t-table__header')
    const fixed = 'th.operation-column.t-table__cell--fixed-right'
    const body = css('td.operation-column.t-table__cell--fixed-right')
    expect(body.position).toBe('sticky')
    expect(header.position).toBe('sticky')
    expect(header.getPropertyValue('contain')).not.toContain('paint')
    expect(header.overflow).not.toBe('hidden')
    expect(Number(header.zIndex)).toBeGreaterThan(Number(body.zIndex))
    expect(css(fixed).position).toBe('sticky')
    const corner = Number(css(fixed).zIndex)
    expect(corner).toBeGreaterThan(Number(header.zIndex))
    expect(css('th.t-table__cell--fixed-left').zIndex).toBe(String(corner))
    expect(Number(header.zIndex)).toBeGreaterThan(Number(css('td.t-table__cell--fixed-left').zIndex))
    expect(Number(getComputedStyle(document.documentElement).getPropertyValue('--layer-dialog-sticky'))).toBeGreaterThan(corner)
    const container = view.get('.t-table__content')
    expect(getComputedStyle(container.element).overflow).toBe('auto')
    expect(getComputedStyle(container.element).maxWidth).toBe('100%')
    const table = view.element as HTMLElement
    for (const surface of ['rgb(247, 248, 250)','rgb(44, 44, 44)']) {
      table.style.setProperty('--sub',surface)
      expect(css('th:nth-child(2)').backgroundColor).toBe(surface)
      expect(css('th.t-table__cell--fixed-left').backgroundColor).toBe(surface)
      expect(css(fixed).backgroundColor).toBe(surface)
    }
  } finally { view.unmount(); sheet.remove() }
})

// jsdom 不做排版。按两种工作区的可用宽度提供几何数据，拖拽事件和列更新仍由 TDesign 实际处理。
const tableCases = [['COMPACT','13px'], ['DEFAULT','14px'], ['RELAXED','15px']].flatMap(([density,fontSize]) => [
  { density, fontSize, mode:'FLUID', width:1634, stripe:false },
  { density, fontSize, mode:'FIXED', width:1408, stripe:true },
])
it.each(tableCases)('uses the TDesign drag line without shifting fixed columns ($mode / $density)', async context => {
  const { density, fontSize, mode, width, stripe } = context
  const sheet = document.createElement('style')
  sheet.textContent = [tableCss, recordsCss, tokensCss, workspaceCss].join('\n')
  const frame = document.createElement('div')
  frame.className = 'workspace'
  frame.dataset.width = mode
  frame.innerHTML = '<div class="workspace-main"><main class="content"></main></div>'
  const content = frame.querySelector('main')!
  document.head.append(sheet)
  document.body.append(frame)
  document.documentElement.setAttribute('theme-mode',stripe ? 'dark' : 'light')
  document.documentElement.dataset.density = density
  const resized = vi.fn()
  const view = mount(AdaptiveTable, {
    attachTo:content,
    props:{ data:[{ id:'1', name:'Ana', team:'Sales' }] },
    attrs:{ onColumnResizeChange:resized },
    global:{ provide:{ [tableStripeKey]:ref(stripe) } },
    slots:{ default:()=>[
      h(RecordColumn,{ type:'multiple', width:'44' }),
      h(RecordColumn,{ colKey:'name', title:'Name', fixed:'left', minWidth:120 }),
      h(RecordColumn,{ colKey:'team', title:'Team', minWidth:160 }),
      h(RecordColumn,{ colKey:'actions', title:'Actions', fixed:'right', width:100, className:'operation-column' }),
    ] },
  })
  const mouse = (el:Element | Document, type:string, clientX:number) =>
    el.dispatchEvent(new MouseEvent(type,{ bubbles:true, clientX }))
  try {
    await flushPromises()
    const table = view.getComponent(Table)
    expect(getComputedStyle(content).maxInlineSize.startsWith('min(100%')).toBe(mode === 'FIXED')
    expect(getComputedStyle(content).marginInline).toBe('auto')
    expect(table.props('resizable')).toBe(true)
    expect(table.props('stripe')).toBe(stripe)
    expect(table.props('columns')).toMatchObject([
      { colKey:'row-select', resizable:false },
      { colKey:'name', minWidth:120 },
      { colKey:'team', minWidth:160 },
      { colKey:'actions', minWidth:100, fixed:'right' },
    ])
    const root = view.element as HTMLElement
    const box = view.get<HTMLElement>('.t-table__content').element
    expect(getComputedStyle(root).overflowX).toBe('clip')
    expect(getComputedStyle(box).overflow).toBe('auto')
    const setWidth = async (size:number) => {
      root.getBoundingClientRect = box.getBoundingClientRect = () => new DOMRect(16,40,size,400)
      window.dispatchEvent(new Event('resize'))
      await flushPromises()
    }
    await setWidth(width)
    const headers = view.findAll<HTMLElement>('th').map(item=>item.element)
    expect(getComputedStyle(headers[1]).fontSize).toBe(fontSize)
    const dataWidth = (width - 44 - 100) / 2
    const widths = [44,dataWidth,dataWidth,100]
    headers.forEach((th,i)=>{
      th.getBoundingClientRect = () => new DOMRect(16 + widths.slice(0,i).reduce((a,b)=>a+b,0),40,widths[i],40)
    })
    const line = view.get<HTMLElement>('.t-table__resize-line').element
    const selectEdge = headers[0].getBoundingClientRect().right - 1
    mouse(headers[0],'mousemove',selectEdge)
    mouse(headers[0],'mousedown',selectEdge)
    mouse(document,'mouseup',selectEdge)
    expect(headers[0].style.cursor).not.toBe('col-resize')
    expect(resized).not.toHaveBeenCalled()
    const edge = headers[1].getBoundingClientRect().right - 1
    mouse(headers[1],'mousemove',edge)
    expect(headers[1].style.cursor).toBe('col-resize')
    mouse(headers[1],'mousedown',edge)
    mouse(document,'mousemove',edge + 40)
    await nextTick()
    expect(line.style.display).toBe('block')
    expect(line.style.left).toBe(44 + dataWidth + 40 + 'px')
    for (const color of ['rgb(21, 91, 197)','rgb(142, 190, 249)']) {
      root.style.setProperty('--accent',color)
      expect(getComputedStyle(line).borderLeftColor).toBe(color)
    }
    expect(getComputedStyle(line).pointerEvents).toBe('none')
    const level = Number(getComputedStyle(line).zIndex)
    expect(level).toBeGreaterThan(Number(getComputedStyle(headers[3]).zIndex))
    expect(level).toBeLessThan(Number(getComputedStyle(root).getPropertyValue('--layer-dialog-sticky')))
    mouse(document,'mouseup',edge + 40)
    await flushPromises()
    expect(line.style.display).toBe('none')
    const name = dataWidth + 40, team = dataWidth - 40
    expect(resized).toHaveBeenCalledWith({ columnsWidth:{ 'row-select':44, name, team, actions:100 } })
    expect(table.props('columns')?.map(col=>col.width)).toEqual(['44',name,team,100])
    const sizes = () => view.findAll<HTMLElement>('colgroup col').map(col=>col.element.style.width)
    const expected = [44,name,team,100].map(size=>size+'px')
    expect(sizes()).toEqual(expected)
    widths[1] = name
    widths[2] = team
    // 从右缘往内拖，操作列的宽度不得缩至声明值以下。
    const actionEdge = headers[3].getBoundingClientRect().right - 1
    mouse(headers[3],'mousemove',actionEdge)
    headers[3].setAttribute('draggable','false')
    mouse(headers[3],'mousedown',actionEdge)
    mouse(document,'mousemove',actionEdge - 60)
    mouse(document,'mouseup',actionEdge - 60)
    await vi.waitFor(()=>expect(headers[3].hasAttribute('draggable')).toBe(false))
    expect(resized).toHaveBeenCalledTimes(2)
    expect(resized).toHaveBeenLastCalledWith({ columnsWidth:{ 'row-select':44, name, team, actions:100 } })
    await view.get('tbody .selection-column input').setValue(true)
    expect(view.emitted('selection-change')?.length).toBe(1)
    expect(sizes()).toEqual(expected)
    await view.setProps({ data:[{ id:'2', name:'Bea', team:'Accounts' }] })
    await flushPromises()
    expect(sizes()).toEqual(expected)
    await setWidth(390)
    expect(table.props('resizable')).toBe(false)
    expect(table.props('columns')?.every(col=>!col.resizable && col.width === undefined)).toBe(true)
    await setWidth(width)
    expect(table.props('resizable')).toBe(true)
    expect(sizes()).toEqual(['44px','','','100px'])
  } finally {
    mouse(document,'mouseup',0)
    delete document.documentElement.dataset.density
    document.documentElement.removeAttribute('theme-mode')
    view.unmount()
    frame.remove()
    sheet.remove()
  }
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

it('inserts the read-only column beside ownership once and respects a later user reorder',()=>{
  const before = {code:'editor.code',ownerScope:'space.ownerScope',status:'common.status'}
  const saved = useTableTools('/dict-items',before)
  saved.move('ownerScope',-1)
  saved.toggle('status',false)
  const current = () => useTableTools('/dict-items',{
    code:before.code, ownerScope:before.ownerScope,
    readOnly:{labelKey:'oa.access.READONLY',initialAfter:'ownerScope'},status:before.status,
  })
  const updated = current()
  expect(updated.visibleIds).toEqual(['ownerScope','readOnly','code'])
  updated.move('readOnly',1)
  expect(current().visibleIds).toEqual(['ownerScope','code','readOnly'])
  updated.reset()
  expect(updated.visibleIds).toEqual(['code','ownerScope','readOnly','status'])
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
