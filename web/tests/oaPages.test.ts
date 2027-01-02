import recordsCss from '../src/assets/styles/records.css?raw'
import { selectOptions } from './controlQueries'
import Versions from '../src/modules/oa/components/Versions.vue'
import * as dialogs from '../src/components/confirmAction'
import { beforeEach, afterEach, expect, it, vi } from 'vitest'
import { setupOaSession } from './oaSession'
import { flushPromises, mount, enableAutoUnmount } from '@vue/test-utils'
import { Button as TButton, Dropdown as TDropdown, MessagePlugin, DatePicker as TDatePicker, Table as TTable } from 'tdesign-vue-next'
import { useSessionStore } from '../src/modules/tenancy/composables/sessionStore'
import { t } from '../src/modules/configuration/composables/messageStore'
import { queryClient, resetQueries } from '../src/utils/queryClient'
import { request } from '../src/utils/apiClient'
import WorkspacePage from '../src/layout/WorkspacePage.vue'
import { useWorkspaceTabs } from '../src/layout/useWorkspaceTabs'
import StartPage from '../src/modules/oa/pages/StartPage.vue'
import StartDialog from '../src/modules/oa/components/StartDialog.vue'
import ListPagination from '../src/components/ListPagination.vue'
import DefinitionsPage from '../src/modules/oa/pages/DefinitionsPage.vue'
import RowStatusSwitch from '../src/components/RowStatusSwitch.vue'
import ApprovalCenter from '../src/modules/oa/pages/ApprovalCenterPage.vue'
import ApprovalDetail from '../src/modules/oa/components/ApprovalDetail.vue'
import ApprovalProgress from '../src/modules/oa/components/ApprovalProgress.vue'
import ApprovalPrint from '../src/modules/oa/components/ApprovalPrint.vue'
import ActionDialog from '../src/modules/oa/components/ActionDialog.vue'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import Designer from '../src/modules/oa/components/Designer.vue'
import ProtocolChoice from '../src/modules/oa/components/ProtocolChoice.vue'
import DelegateList from '../src/modules/oa/components/DelegateList.vue'
import OaPicker from '../src/modules/oa/components/OaPicker.vue'
import SysDict from '../src/components/SysDict.vue'
import { createMemoryHistory, createRouter, routeLocationKey, RouterView } from 'vue-router'
import { defineComponent, h, KeepAlive, nextTick } from 'vue'

vi.mock('../src/utils/apiClient', async importOriginal => ({
  ...await importOriginal<typeof import('../src/utils/apiClient')>(), request: vi.fn(),
  readPaginationConfiguration:()=>({defaultSize:10,maxSize:100,sizes:[10,20,50,100]}),
}))
const api = vi.mocked(request)
enableAutoUnmount(afterEach)
beforeEach(() => {
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  resetQueries()
  api.mockReset()
  setupOaSession()
  vi.spyOn(MessagePlugin, 'success')
})
afterEach(() => {vi.restoreAllMocks()})
const global = { stubs:{ PageDialog:{ template:'<section><slot/><slot name="footer"/></section>' } } }
const start = {
  version:{id:'101',definitionId:'11',name:'Travel',versionNo:3,bindingMode:'FORM_SCHEMA'},
  fields:[{key:'name',label:'Project',kind:'text',required:true},{key:'salary',label:'Salary',kind:'integer'}],
  fieldPermissions:{name:'EDIT',salary:'HIDDEN'},
}
it('warns switched administrators before entry and blocks both launch cards and direct restart dialogs',async()=>{
  const session=useSessionStore()
  session.current={...session.current!,originTenantId:'1',canSwitchTenant:true}
  api.mockResolvedValue({items:[start.version],page:1,pageSize:10,total:1})
  const view=mount(StartPage,{global:{stubs:{...global.stubs,SysDict:true,OfflineIcon:true}}})
  await flushPromises()
  expect(view.text()).toContain('请使用企业本地账号发起审批')
  expect(view.text()).not.toContain(t('oa.startHint'))
  expect(view.get('button.workflow').attributes('disabled')).toBeDefined()
  await view.get('button.workflow').trigger('click')
  expect(view.findComponent(StartDialog).exists()).toBe(false)
  const restart=mount(StartDialog,{props:{definitionId:'11',previous:detail},global})
  await flushPromises()
  expect(restart.text()).toContain(t('oa.localAccountRequired'))
  expect(restart.find('form').exists()).toBe(false)
  expect(button(restart,'oa.submit').props().disabled).toBe(true)
  expect(api.mock.calls.map(([path])=>path)).toEqual(['/oa/definitions/available'])
})

it('allows a native account with switching privileges and rechecks the tenant before submission',async()=>{
  const session=useSessionStore()
  session.current={...session.current!,canSwitchTenant:true}
  api.mockResolvedValueOnce({items:[start.version],page:1,pageSize:10,total:1}).mockResolvedValueOnce(start)
  const view=mount(StartPage,{global:{stubs:{...global.stubs,SysDict:true,OfflineIcon:true}}})
  await flushPromises()
  expect(view.text()).toContain(t('oa.startHint'))
  await view.get('button.workflow').trigger('click')
  await flushPromises()
  expect(button(view,'oa.submit').props().disabled).toBe(false)
  expect(api.mock.calls[1][0]).toBe('/oa/definitions/11/start-form')
  const dialog=view.getComponent(StartDialog)
  const inputs=dialog.findAll('form input:not([type=hidden])')
  await inputs[0].setValue('Trip')
  await inputs[1].setValue('LuXiu')
  const form=dialog.get('form')
  session.current={...session.current!,tenantId:'9',tenant:{...session.current!.tenant,id:'9'}}
  await form.trigger('submit')
  expect(dialog.text()).toContain(t('oa.localAccountRequired'))
  expect(button(view,'oa.submit').props().disabled).toBe(true)
  expect(api.mock.calls.some(([path])=>path==='/oa/instances')).toBe(false)
})

it('allocates desktop and mobile catalog space with CSS and scrolls only the workflow list', async () => {
  api.mockResolvedValue({ items:[start.version], page:1, pageSize:10, total:1 })
  vi.stubGlobal('innerWidth', 1920)
  vi.stubGlobal('innerHeight', 900)
  const host = document.createElement('main')
  host.dataset.workspaceScroll = ''
  document.body.append(host)
  const view = mount(StartPage, { attachTo:host, global:{ stubs:{ OfflineIcon:true } } })
  try {
    await flushPromises()
    const list = view.get<HTMLElement>('.oa-launch > .workflow-list')
    expect(list.classes()).toContain('overflow-auto')
    expect(view.findComponent(ListPagination).exists()).toBe(false)
    expect(view.find('.pager').exists()).toBe(false)
    expect(recordsCss).toContain('.oa-launch > .workflow-list { flex-basis:0; }')
    expect(recordsCss).toContain('> .oa-launch) { height:100dvh; }')
    for (const width of [1920, 390, 1920]) {
      vi.stubGlobal('innerWidth', width)
      window.dispatchEvent(new Event('resize'))
      await flushPromises()
      expect(list.element.style.height).toBe('')
    }
  } finally { host.remove(); vi.unstubAllGlobals() }
})

it('groups all authorized launch cards across API pages and searches by readable workflow name',async()=>{
  useSessionStore().dicts = { oa_process_category: [
    {value:'A', label:'Travel', status:1}, {value:'B', label:'Equipment', status:1},
    {value:'C', label:'Projects', status:1}, {value:'D', label:'Disabled', status:2},
  ] }
  const items = Array.from({length:12}, (_,i) => ({
    ...start.version, id:String(i+1), definitionId:String(i+13), name:i === 11 ? 'Laptop' : 'Trip '+i,
    code:'LONG_PROCESS_CODE_'+i, category:i === 11 ? 'B' : 'A', bindingMode:i === 11 ? 'CUSTOM_ROUTE' : 'FORM_SCHEMA',
  }))
  api.mockImplementation(async (_, options) => {
    const term=options?.query?.keyword
    const page=Number(options?.query?.page)
    const all=term ? items.filter(row=>row.name.includes(String(term))) : items
    return {page,pageSize:10,items:all.slice((page-1)*10,page*10),total:all.length}
  })
  const view=mount(StartPage,{global:{stubs:{OfflineIcon:true}}})
  await flushPromises()
  const counts=()=>view.findAll('.category-pills .count').map(el=>el.text())
  expect(counts()).toEqual(['12','11','1','0'])
  expect(view.get('.category-pills').text()).not.toContain('Disabled')
  expect(view.findAll('button.workflow')).toHaveLength(12)
  expect(view.findAll('.workflow-group').map(group => group.findAll('button.workflow').length)).toEqual([11,1])
  expect(view.findComponent(ListPagination).exists()).toBe(false)
  expect(view.get('h2 .count').text()).toBe('11')
  expect(view.find('.workflow .version').exists()).toBe(false)
  expect(view.get('.workflow-list').text()).not.toContain('v3')
  expect(view.find('.workflow code').exists()).toBe(false)
  expect(view.get('.workflow-list').html()).not.toContain('LONG_PROCESS_CODE_')
  const searchLabel = t('facet.search', { title:t('oa.workflow') })
  expect(view.get('.start-filters input').attributes()).toMatchObject({placeholder:searchLabel,'aria-label':searchLabel})
  expect(view.get('.workflow-foot').text()).toBe(t('oa.startNow'))
  expect(view.get('.workflow-list').text()).not.toContain(t('oa.launch.FORM_SCHEMA'))
  expect(view.get('.launch-link').text()).toBe(t('oa.startNow'))
  await view.findAll('.category-pills button')[2].trigger('click')
  expect(view.findAll('button.workflow')).toHaveLength(1)
  expect(view.get('h2').text()).toContain('Equipment')
  expect(view.get('.workflow-foot').text()).toBe(t('oa.startNow'))
  expect(view.get('.workflow-list').text()).not.toContain(t('oa.launch.CUSTOM_ROUTE'))
  await view.get('.start-filters input').setValue(' Laptop ')
  await view.get('.start-filters').trigger('submit')
  await flushPromises()
  expect(counts()).toEqual(['1','0','1','0'])
  await button(view,'common.reset').trigger('click')
  await flushPromises()
  expect(counts()).toEqual(['12','11','1','0'])
  expect(view.get('.category-pills button').attributes('aria-pressed')).toBe('true')
  expect(view.findAll('button.workflow')).toHaveLength(12)
})

it('mounts the approval dialog only after the published form is ready', async () => {
  let finish!: (value: typeof start) => void
  api.mockImplementationOnce(() => new Promise(resolve => { finish = resolve }))
  const view = mount(StartDialog,{props:{definitionId:'11'},attachTo:document.body,
    global:{stubs:{ApprovalFields:true}}})
  try {
    await flushPromises()
    expect(document.querySelector('.page-dialog')).toBeNull()
    finish(start)
    await flushPromises()
    expect(document.querySelectorAll('.page-dialog')).toHaveLength(1)
    expect(document.querySelector('.page-dialog approval-fields-stub')).toBeTruthy()
  } finally { view.unmount() }
})

it('releases the loading overlay when the approval request ends without an error message', async () => {
  api.mockRejectedValueOnce(new Error('')).mockResolvedValueOnce(start)
  const view = mount(StartDialog, { props: { definitionId: '11' }, global: { stubs: { ApprovalFields: true, teleport: true } } })
  await flushPromises()
  expect(view.get('.page-dialog .t-alert').text()).toContain(t('client.failed'))
  await button(view, 'common.retry').trigger('click')
  await flushPromises()
  expect(view.find('.page-dialog approval-fields-stub').exists()).toBe(true)
})

it('launches the displayed published version with explicit input, required fields and a scoped payload',async()=>{
  api.mockResolvedValueOnce(start).mockResolvedValueOnce({id:'123'})
  const view = mount(StartDialog,{props:{definitionId:'11'},global})
  await flushPromises()
  expect(api.mock.calls[0][0]).toBe('/oa/definitions/11/start-form')
  expect(view.text()).not.toContain('Salary')
  const submit=()=>view.findAllComponents(TButton).find(item=>item.text().includes(t('oa.submit')))!.trigger('click')
  await submit()
  expect(api).toHaveBeenCalledTimes(1)
  await vi.waitFor(() => expect(view.text()).toContain(t('form.required',{label:'Project'})))
  const inputs=view.findAll('form input:not([type=hidden])')
  await inputs[0].setValue('Trip')
  await inputs[1].setValue('LuXiu')
  await submit()
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/instances',expect.objectContaining({method:'POST',body:{
    definitionId:'11',processVersion:3,title:'Trip',data:{name:'LuXiu'},selections:{},
  }}))
  expect(view.emitted('saved')).toHaveLength(1)
})

it('uses the row version for status and blocks duplicate and unauthorized definition actions',async()=>{
  const row={id:'32',name:'Trip',status:1,version:5}
  const list={template:'<div><slot name="header"/><slot name="status" :row="row"/><slot name="actions" :row="row"/></div>',
    setup:()=>({row,load:vi.fn()})}
  const options={global:{stubs:{PagedRecords:list}}}
  const view=mount(DefinitionsPage,options)

  api.mockResolvedValue({})
  await view.getComponent(RowStatusSwitch).get('.t-switch').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/definitions/32/status',{method:'PUT',body:{version:5,status:2}})
  view.unmount()
  useSessionStore().allowed=(code?:string)=>code==='oa.definition.view'
  const readOnly=mount(DefinitionsPage,options)
  expect(readOnly.find('.t-switch').exists()).toBe(false)
  expect(readOnly.text()).not.toContain(t('oa.new'))
  expect(readOnly.find('[aria-label="'+t('common.publish')+'"]').exists()).toBe(false)
})

const instance = {
  id:'1', title:'Expenses', serialNo:'OA-100', processName:'Travel', definitionId:'11',
  initiatorId:'10', initiatorName:'Ann', status:'RUNNING', version:9,
}
const task = {
  id:'2', assigneeId:'10', assigneeName:'Ann', nodeName:'Budget', nodeKey:'b', status:'PENDING',
  version:3, kind:'APPROVAL', batchId:'batch',
}
const detail = {
  instance, tasks:[task], canPrint:true, data:{memo:'Original', amount:0, salary:'Secret'},
  fields:[{key:'memo',kind:'text',label:'Memo',required:true},{key:'amount',kind:'integer',label:'Amount'},...start.fields.slice(1)],
  fieldPermissions:{memo:'EDIT',amount:'READONLY',salary:'HIDDEN'},
  copies:[{id:'7', recipientId:'10'}],
  flowGraph:{
    nodes:(['PASSED','CURRENT','PENDING','REJECTED'] as const).map((status,i)=>({
      key:'abcd'[i],type:['START','APPROVAL','APPROVAL','END'][i], name:'Stage '+i,status,
    })),
    edges:[{sourceNodeId:'a',targetNodeId:'b'},{sourceNodeId:'b',targetNodeId:'c'},{sourceNodeId:'c',targetNodeId:'d'}],
  },
}
const page = {items:[instance],page:1,pageSize:10,total:1}
it('uses the same 24 columns for start, readonly, task edits and resubmission without counting hidden fields', async()=>{
  const fields = [
    {key:'memo',kind:'text',label:'Memo',span:12},
    {key:'amount',kind:'integer',label:'Amount',span:12},
    {key:'salary',kind:'integer',label:'Secret',span:6},
    ...['a','b','c'].map(key=>({key,kind:'text',label:key,span:8})),
    {key:'note',kind:'textarea',label:'Note'},
  ]
  const fieldPermissions={...detail.fieldPermissions,a:'READONLY',b:'READONLY',c:'READONLY',note:'EDIT'}
  const createdAt='2026-04-02T02:20:00Z'
  const expected=['span 12','span 12','span 8','span 8','span 8','span 24']
  const widths=(wrapper:ReturnType<typeof mount>)=>wrapper.findAll<HTMLElement>('.schema-grid .schema-cell').map(el=>el.element.style.gridColumn)
  api.mockImplementation(async path=>{
    if (path==='/oa/definitions/11/preview-route') return []
    if (path==='/oa/definitions/11/start-form') return {...start,fields,fieldPermissions}
    throw new Error('Unexpected request '+path)
  })
  const requestForm=mount(StartDialog,{props:{definitionId:'11'},global})
  await flushPromises()
  expect(widths(requestForm)).toEqual(expected)
  expect(requestForm.find('.document-fields').exists()).toBe(false)
  expect(requestForm.text()).not.toContain('Secret')
  requestForm.unmount()
  for (const [context,status,editable] of [['mine','RUNNING',false],['task','RUNNING',true],['mine','RETURNED',true]] as const) {
    api.mockResolvedValueOnce({...detail,instance:{...instance,status,createdAt}, fields,fieldPermissions})
    const view=mount(ApprovalDetail,{props:{reference:{context,id:context==='task'?'2':'1'}},global})
    await flushPromises()
    expect(widths(view)).toEqual(expected)
    expect(view.get('.doc-hero h2').text()).toBe(instance.title)
    expect(view.get('.doc-hero .oa-state').text()).toBe(t('oa.state.'+status))
    expect(view.get('.doc-meta code').text()).toBe(instance.serialNo)
    expect(view.get('.doc-meta .initiator').text()).toContain(instance.initiatorName)
    expect(view.get('.doc-meta time').attributes('datetime')).toBe(createdAt)
    expect(view.get('.sheet-head').text()).toContain(t('oa.fieldCount',{count:6}))
    expect(view.get('.sheet-head').find('.t-tag').exists()).toBe(!editable)
    expect(view.get('.document-fields').find('input').exists()).toBe(editable)
    expect(view.findAll('.document-fields .schema-cell')[1].get('.read-value').text()).toBe('0')
    expect(view.get('.document-fields .empty-value .read-value').text()).toBe('—')
    expect(view.text()).not.toContain('Secret')
    view.unmount()
  }
})

it('presents the history from initiation to completion, preserving ties and coloring each action semantically',()=>{
  const actions = ['START','BRANCH','TRANSFER','DELEGATE','ADD_BEFORE','ADD_AFTER','AUTO_APPROVE','AUTO_SKIP',
    'APPROVE','RETURN','WITHDRAW','REJECT','TERMINATE','APPROVED']
  const tones = ['start','routed','routed','routed','routed','routed','auto','auto',
    'approved','stopped','stopped','stopped','stopped','approved']
  const records = actions.map((action,i)=>({id:String(i+1), action, operatorName:'Actor '+i,
    createdAt:'2026-04-02T02:20:0'+Math.floor(i/2)+'Z'}))
  const view=mount(ApprovalProgress,{props:{detail:{records}}})
  const rows=view.findAll('.t-timeline-item')
  expect(rows.map(row=>row.get('.participant').text())).toEqual(records.map(record=>record.operatorName))
  expect(rows.map(row=>row.get('.record-head time').attributes('datetime'))).toEqual(records.map(record=>record.createdAt))
  for (const [i,row] of rows.entries()) {
    expect(row.classes()).toContain(tones[i])
    expect(row.find('.t-timeline-item__dot svg').exists()).toBe(true)
  }
  expect(rows[0].get('strong').text()).toBe(t('oa.start'))
  expect(rows.at(-1)!.get('strong').text()).toBe(t('oa.state.APPROVED'))
})
it('places appended copies at their actual time without changing ties or the response array',()=>{
  const records = [
    { id:'1', action:'START', createdAt:'2026-04-02T10:00:00+08:00' },
    { id:'2', action:'APPROVE', createdAt:'2026-04-02T03:00:00Z' },
    { id:'3', action:'CC', createdAt:'2026-04-02T02:00:00Z' },
  ]
  const view=mount(ApprovalProgress,{props:{detail:{records}}})
  expect(view.findAll('.record-head time').map(time=>time.attributes('datetime')))
    .toEqual([records[0].createdAt,records[2].createdAt,records[1].createdAt])
  expect(records.map(record=>record.id)).toEqual(['1','2','3'])
})
it('uses the recorded recipient name, resolves copies by user and never prints a raw target ID',()=>{
  const view=mount(ApprovalProgress,{props:{detail:{
    copies:[{recipientId:'110000000000001',recipientName:'Bob'}],
    records:[{id:'1',action:'CC',targetUserId:'110000000000001'},
      {id:'2',action:'CC',targetUserId:'110000000000002',targetUserName:'Eva'},
      {id:'3',action:'CC',targetUserId:'110000000000003'}],
  }}})
  expect(view.text()).toContain('Bob')
  expect(view.text()).toContain('Eva')
  expect(view.text()).not.toMatch(/\d{15}/)
})
const canvas = {name:'FlowCanvas', props:['graph','interactive'],template:'<div data-flow />', setup:()=>({center:vi.fn()})}
const centerStubs = { ...global.stubs, SysDict:true, FlowCanvas:canvas,
  TableActionIcon:{props:['label'],template:'<button :aria-label="label"/>'} }
const dialogButtons = (wrapper:ReturnType<typeof mount>) => wrapper.findAllComponents(TButton)
const button = (wrapper:ReturnType<typeof mount>,key:string) => dialogButtons(wrapper).find(item=>item.text()===t(key))!
it.each(['tasks','instances'] as const)('keeps %s tabs beside the title and its own actions after the search controls', async section=>{
  api.mockResolvedValue({items:[],total:0,page:1,pageSize:10})
  const view=mount(ApprovalCenter,{attachTo:document.body,props:{section},global:{stubs:centerStubs}})
  await flushPromises()
  const labels = section==='tasks'
    ? ['oa.pending','oa.done','oa.allTasks','oa.copies','oa.delegates']
    : ['menu.oa.instances','oa.copies','menu.oa.monitor']
  const expected = section==='tasks' ? [t('oa.batchApprove')+' (0)','','','',t('common.add')] : ['','',t('oa.statistics')]
  for (const [i,key] of labels.entries()) {
    await button(view,key).trigger('click')
    await flushPromises()
    const tabs=view.get('.page-heading > h1 + .page-section-tabs')
    expect(tabs.findAll('button').map(el=>el.text())).toEqual(labels.map(k=>t(k)))
    expect(tabs.get('[aria-selected=true]').text()).toBe(t(key))
    expect(view.get('.page-section-tabs + .heading-actions').text()).toContain(t('common.refresh'))
    expect(view.get('.heading-actions').findAll('button').every(el=>el.element.closest('.table-tools'))).toBe(true)
    expect(view.findAll('.toolbar')).toHaveLength(1)
    expect(view.find('.toolbar .toolbar').exists()).toBe(false)
    const actions=view.find('.toolbar .toolbar-actions')
    if (!expected[i]) {
      expect(actions.exists()).toBe(false)
      await button(view,'table.hideFilters').trigger('click')
      expect(view.get('form.toolbar').attributes('aria-hidden')).toBe('true')
      await vi.waitFor(()=>expect(view.get<HTMLElement>('.toolbar-fold').element.style.display).toBe('none'))
      continue
    }
    expect(actions.text()).toBe(expected[i])
    expect(actions.get('button').attributes('disabled') !== undefined).toBe(key==='oa.pending')
    await button(view,'table.hideFilters').trigger('click')
    expect(view.get('form.toolbar .filter-fields').attributes('aria-hidden')).toBe('true')
    await vi.waitFor(()=>expect(view.get<HTMLElement>('.filter-fold').element.style.display).toBe('none'))
    expect(view.get('.toolbar-actions').isVisible()).toBe(true)
  }
})

it.each(['oa.done','oa.allTasks'])('keeps the title, serial and last time column before the fixed actions in %s', async key=>{
  const title='冬季交流会会场物资领用'
  const serialNo='OA-20261227-AWHV7LZ5S8PQ'
  api.mockResolvedValue({...page,items:[{task,instance:{...instance,title,serialNo}}],total:1})
  const view=mount(ApprovalCenter,{props:{section:'tasks'},global:{stubs:centerStubs}})
  await flushPromises()
  await button(view,key).trigger('click')
  await flushPromises()
  const columns = view.getComponent(TTable).props('columns')!
  expect(columns.reduce((sum,col)=>sum+Number(col.width ?? col.minWidth),0)).toBeLessThanOrEqual(1600)
  expect(columns.at(-1)?.fixed).toBe('right')
  expect(columns.at(-2)?.colKey).toBe(key==='oa.done'?'finishedAt':'createdAt')
  expect(columns.find(c=>c.colKey==='title')).toMatchObject({width:192,ellipsis:false})
  expect(columns.find(c=>c.colKey==='serialNo')).toMatchObject({width:224,ellipsis:false})
  const first=view.get('.t-table tbody tr')
  expect(first.text()).toContain(title)
  expect(first.text()).toContain(serialNo)
  expect(first.get('td .record-cell span.whitespace-normal').text()).toBe(title)
})

it('shows business serials but hides primary keys in approval lists and details', async () => {
  const id='885239092219973'
  const unsafe={...instance,id,serialNo:'OA-'+id}
  api.mockImplementation(async path=>path==='/oa/instances'
    ? {...page,items:[unsafe,instance],total:2} : {...detail,instance:unsafe})
  const view=mount(ApprovalCenter,{props:{section:'instances'},global:{stubs:centerStubs}})
  await flushPromises()
  expect(view.text()).toContain(instance.serialNo)
  expect(view.text()).not.toContain(id)
  const modal=mount(ApprovalDetail,{props:{reference:{context:'mine',id}},global})
  await flushPromises()
  expect(modal.get('.doc-meta code').text()).toBe('—')
  expect(modal.text()).not.toContain(id)
})

it('only requests ALL after an authorized switch and never offers updates or printing on a monitoring detail', async()=>{
  api.mockImplementation(async path=>path==='/oa/instances' ? page : detail)
  const view=mount(ApprovalCenter,{props:{section:'instances'},global:{stubs:centerStubs}})
  await flushPromises()
  expect(api.mock.calls[0][0]).toBe('/oa/instances')
  expect(api.mock.calls[0][1]?.query?.scope).toBeUndefined()
  await button(view,'menu.oa.monitor').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/instances',expect.objectContaining({query:expect.objectContaining({scope:'ALL'})}))
  await view.get('[aria-label="'+t('oa.detail')+'"]').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/instances/1',expect.objectContaining({query:{scope:'ALL'}}))
  const modal=view.getComponent(ApprovalDetail)
  expect(modal.text()).toContain('Original')
  expect(modal.text()).not.toContain('Secret')
  expect(modal.find('input').exists()).toBe(false)
  for (const code of ['print','withdraw','remind','approve','again']) expect(modal.text()).not.toContain(t('oa.'+code))
  await modal.findAll('.t-tabs__nav-item').find(item=>item.text()===t('oa.graph'))!.trigger('click')
  await flushPromises()
  const diagram=modal.getComponent({name:'FlowCanvas'})
  expect(diagram.props('graph')).toEqual(detail.flowGraph)
  expect(diagram.props('interactive')).toBeFalsy()
  expect(api.mock.calls.every(([url])=>!url.includes('/definitions'))).toBe(true)
})

it('never widens a personal user scope via query or a hidden monitor control',async()=>{
  useSessionStore().allowed=(permission?:string)=>permission==='oa.instance.view'
  api.mockImplementation(async path=>path==='/oa/instances' ? page : detail)
  const view=mount(ApprovalCenter,{props:{section:'instances'},global:{stubs:centerStubs,
    provide:{[routeLocationKey as symbol]:{query:{scope:'ALL',detail:'1'}}}}})
  await flushPromises()
  expect(view.text()).not.toContain(t('menu.oa.monitor'))
  expect(api.mock.calls.map(([url])=>url).sort()).toEqual(['/oa/instances','/oa/instances/1'])
  for (const [,options] of api.mock.calls) expect(options?.query?.scope).toBeUndefined()
})

it.each([
  { section:'tasks', key:'taskId', id:'2', context:'task' },
  { section:'instances', key:'detail', id:'1', context:'mine' },
] as const)('consumes $key once without losing the open detail or restoring it on menu navigation',async({section,key,id,context})=>{
  const base='/oa/'+section
  const rows=section==='tasks' ? {...page,items:[{instance,task}]} : page
  api.mockImplementation(async path=>path===base ? rows : detail)
  let workspace!:ReturnType<typeof useWorkspaceTabs>
  const Host=defineComponent({
    setup(){
      workspace=useWorkspaceTabs()
      return ()=>h('section',workspace.tabs.map(tab=>h(KeepAlive,{key:tab.serial},{
        default:()=>workspace.current.value===tab || tab.mounting ? h(WorkspacePage,{tab}) : null,
      })))
    },
  })
  const router=createRouter({history:createMemoryHistory(),routes:[{path:'/',component:Host,children:[
    {path:'home',component:{template:'<div>Home</div>'}},
    {path:'oa/'+section,component:ApprovalCenter,props:{section}},
  ]}]})
  await router.push('/home')
  const view=mount(RouterView,{global:{plugins:[router],stubs:centerStubs}})
  await router.push(base+'?'+key+'='+id+'&source=workbench&filter=a&filter=b#pending')
  await flushPromises()
  expect(router.currentRoute.value.fullPath).toBe(base+'?source=workbench&filter=a&filter=b#pending')
  expect(workspace.current.value?.route.fullPath).toBe(router.currentRoute.value.fullPath)
  expect(view.getComponent(ApprovalDetail).props('reference')).toEqual({context,id})
  await button(view,'common.close').trigger('click')
  await flushPromises()
  await router.push('/home')
  await workspace.navigate(base)
  await flushPromises()
  expect(router.currentRoute.value.query[key]).toBeUndefined()
  expect(view.findComponent(ApprovalDetail).exists()).toBe(false)
  expect(api.mock.calls.filter(([path])=>path===base+'/'+id)).toHaveLength(1)
  await router.push(base+'?'+key+'=3')
  await flushPromises()
  expect(view.getComponent(ApprovalDetail).props('reference')).toEqual({context,id:'3'})
  expect(router.currentRoute.value.fullPath).toBe(base)
})

it('replaces the instance detail URL outside workspace tabs without dropping unrelated query values or the hash',async()=>{
  api.mockImplementation(async path=>path==='/oa/instances' ? page : detail)
  const router=createRouter({history:createMemoryHistory(),routes:[
    {path:'/oa/instances',component:ApprovalCenter,props:{section:'instances'}},
  ]})
  await router.push('/oa/instances?detail=1&ref=mail#approval')
  const view=mount(RouterView,{global:{plugins:[router],stubs:centerStubs}})
  await flushPromises()
  expect(router.currentRoute.value.fullPath).toBe('/oa/instances?ref=mail#approval')
  expect(view.getComponent(ApprovalDetail).props('reference')).toEqual({context:'mine',id:'1'})
  await button(view,'common.close').trigger('click')
  await flushPromises()
  expect(view.findComponent(ApprovalDetail).exists()).toBe(false)
  expect(router.currentRoute.value.fullPath).toBe('/oa/instances?ref=mail#approval')
})

it('opens a workbench task without loading its definition, validates required edits and posts only permitted fields', async()=>{
  api.mockImplementation(async path=>path==='/oa/tasks' ? {...page,items:[{instance,task}]} : detail)
  const router=createRouter({history:createMemoryHistory(),routes:[
    {path:'/oa/tasks',component:ApprovalCenter,props:{section:'tasks'}},
  ]})
  await router.push('/oa/tasks?taskId=2')
  const view=mount(RouterView,{global:{plugins:[router],stubs:centerStubs}})
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/tasks',expect.objectContaining({query:expect.objectContaining({state:'PENDING'})}))
  const modal=view.getComponent(ApprovalDetail)
  expect(modal.text()).not.toContain('Secret')
  expect(modal.get('.read-value').text()).toBe('0')
  const edit=modal.get('.document-fields input')
  await edit.setValue('')
  vi.spyOn(MessagePlugin, 'warning')
  await button(view,'oa.approve').trigger('click')
  await flushPromises()
  expect(modal.get('.document-fields .t-input__extra').text()).toContain('Memo')
  expect(view.findComponent(ActionDialog).exists()).toBe(false)
  await edit.setValue('Approved travel')
  await button(view,'oa.approve').trigger('click')
  await flushPromises()
  await view.getComponent(ActionDialog).get('textarea').setValue('  Done  ')
  await button(view,'form.confirm').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/tasks/2/approve',{method:'POST',body:{version:3,comment:'Done',data:{memo:'Approved travel'}}})
  expect(view.findComponent(ApprovalDetail).exists()).toBe(false)
  expect(router.currentRoute.value.fullPath).toBe('/oa/tasks')
})

it('does not overwrite unsaved edits when a live task version changes and blocks stale commits',async()=>{
  api.mockResolvedValue(detail)
  const view=mount(ApprovalDetail,{props:{reference:{context:'task',id:'2'}},global})
  await flushPromises()
  await view.get('.document-fields input').setValue('Local change')
  queryClient.setQueriesData({queryKey:['oa-detail']},{...detail,data:{memo:'Server value'},tasks:[{...task,version:4}]})
  await vi.waitFor(()=>expect(view.text()).toContain(t('oa.refreshPrompt')))
  expect(view.get('input').element.value).toBe('Local change')
  expect(button(view,'oa.approve').props().disabled).toBe(true)
  const confirm=vi.spyOn(dialogs, 'confirmAction').mockRejectedValue('cancel')
  await button(view,'common.close').trigger('click')
  await flushPromises()
  expect(confirm).toHaveBeenCalled()
  expect(view.emitted('close')).toBeUndefined()
})

it('keeps the main mobile decisions visible and routes secondary commands through More actions',async()=>{
  vi.stubGlobal('matchMedia', (query:string) => ({
    matches: query==='(max-width: 860px)', media:query, addEventListener() {}, removeEventListener() {},
  }))
  try {
    api.mockResolvedValueOnce({...detail,tasks:[task,{...task,id:'3',assigneeId:'12'}]})
      .mockResolvedValueOnce([{key:'a',name:'Stage 0'}])
    const view=mount(ApprovalDetail,{props:{reference:{context:'task',id:'2'}},global})
    await flushPromises()
    expect(view.get('.request-actions').findAll('button').map(item=>item.text())).toEqual(
      ['common.close','oa.print','oa.approve','oa.reject','table.more'].map(key=>t(key)))
    const menu=view.getComponent(TDropdown)
    expect(menu.props('maxColumnWidth')).toBe('var(--lx-dropdown-width)')
    expect(menu.props('options')!.map(item=>item.value))
      .toEqual(['return','transfer','delegate','add-before','add-after','remove-sign','cc'])
    menu.props('options')![0].onClick!('return', { e:new MouseEvent('click') })
    await flushPromises()
    expect(view.getComponent(ActionDialog).props('action')).toBe('return')
    expect(api.mock.calls[1][0]).toBe('/oa/tasks/2/return-nodes')
    expect(button(view,'form.confirm').props().disabled).toBe(true)
  } finally {
    vi.unstubAllGlobals()
  }
})

it('requires an explicit historical return node and sends the selected key',async()=>{
  api.mockResolvedValueOnce(detail).mockResolvedValueOnce([{key:'a',name:'Stage 0'}]).mockResolvedValueOnce({})
  const view=mount(ApprovalDetail,{props:{reference:{context:'task',id:'2'}},global})
  await flushPromises()
  await button(view,'oa.return').trigger('click')
  await flushPromises()
  expect(api.mock.calls[1][0]).toBe('/oa/tasks/2/return-nodes')
  expect(button(view,'form.confirm').props().disabled).toBe(true)
  view.getComponent(AdaptiveSelect).vm.$emit('update:modelValue','a')
  await nextTick()
  await button(view,'form.confirm').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/oa/tasks/2/return',{method:'POST',body:{version:3,comment:null,targetNodeKey:'a'}})
})
it('reads a CC receipt in its own context and refetches without exposing initiator operations',async()=>{
  api.mockResolvedValueOnce(detail).mockResolvedValueOnce({}).mockResolvedValueOnce({...detail,copies:[{id:'7',readAt:'2026-12-19'}]})
  const view=mount(ApprovalDetail,{props:{reference:{context:'cc',id:'7'}},global})
  await flushPromises()
  expect(button(view,'oa.withdraw')).toBeUndefined()
  await button(view,'oa.markRead').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/tasks/cc/7/read',{method:'PUT'})
  expect(button(view,'oa.markRead')).toBeUndefined()
  expect(view.emitted('changed')).toHaveLength(1)
})

it.each(['task','cc','mine','monitor'] as const)('only prints a permitted %s render with its access reference',async context=>{
  const print=vi.fn()
  api.mockResolvedValue({layoutJson:'{"panels":[]}',printData:{name:'Trip'}})
  const frame={name:'HiprintFrame',props:['layoutJson','printData'],template:'<div/>',setup:()=>({print})}
  const view=mount(ApprovalPrint,{props:{instanceId:'1',reference:{context,id:'7'}},global:{stubs:{...global.stubs,HiprintFrame:frame}}})
  await flushPromises()
  if(context==='monitor'){
    expect(api).not.toHaveBeenCalled()
    expect(view.findComponent({name:'HiprintFrame'}).exists()).toBe(false)
    return
  }
  expect(api).toHaveBeenCalledWith('/oa/instances/1/print',expect.objectContaining({
    query:context==='mine'?undefined:{[context+'Id']:'7'},
  }))
  const preview=view.getComponent({name:'HiprintFrame'})
  expect(preview.props('printData')).toEqual({name:'Trip'})
  expect(button(view,'printing.print').props().disabled).toBe(true)
  preview.vm.$emit('ready')
  await nextTick()
  await button(view,'printing.print').trigger('click')
  expect(print).toHaveBeenCalledOnce()
})

const fields=[{key:'reason',kind:'text',label:'Reason',required:true}]
const dictionaries={
  oa_node_type:[{value:'APPROVAL',label:t('oa.node.APPROVAL')}],
  oa_field_access:[{value:'EDIT',label:t('oa.access.EDIT')},{value:'READONLY',label:t('oa.access.READONLY')}],
  common_status:[{value:'1',label:'On'},{value:'2',label:'Off'}],
  oa_process_category:[{value:'other',label:'Inactive',isDefault:true,status:2},{value:'HR',label:'Human Resources'}],
}
const designerStubs = { ...global.stubs, FlowCanvas:canvas, OaPicker:true, SysDict:true }
it('流程设计器在桌面检查流程、切页签时复位正文滚动区，手机恢复后仍能定位',async({onTestFinished})=>{
  useSessionStore().dicts=dictionaries
  onTestFinished(()=>{ vi.unstubAllGlobals() })
  vi.stubGlobal('innerWidth',1920)
  const view=mount(Designer,{global:{stubs:designerStubs}})
  await flushPromises()
  const content=view.get<HTMLElement>('.properties .t-tabs__content').element
  const header=view.get('.properties .t-tabs__header').element
  expect(header.parentElement).toBe(content.parentElement)
  view.getComponent(ProtocolChoice).vm.$emit('update:modelValue','CUSTOM_ROUTE')
  await flushPromises()
  for(const scrollTop of [464,436]) {
    content.scrollTop=scrollTop
    await button(view,'oa.validation').trigger('click')
    await flushPromises()
    expect(content.scrollTop).toBe(0)
    expect(content.querySelector('.t-form-item-tips')).not.toBeNull()
  }
  content.scrollTop=464
  await view.findAll('.t-tabs__nav-item').find(item=>item.text()===t('oa.node'))!.trigger('click')
  await flushPromises()
  expect(content.scrollTop).toBe(0)
  vi.stubGlobal('innerWidth',390)
  await button(view,'oa.validation').trigger('click')
  await flushPromises()
  vi.stubGlobal('innerWidth',1920)
  content.scrollTop=464
  await button(view,'oa.validation').trigger('click')
  await flushPromises()
  expect(content.scrollTop).toBe(0)
  expect(api).not.toHaveBeenCalled()
})
it('keeps the draft blank until each required choice is explicit, edits the tree and guards against losing a draft',async()=>{
  useSessionStore().dicts=dictionaries
  api.mockImplementation(async url=>url.endsWith('/fields')?fields:{})
  const view=mount(Designer,{global:{stubs:designerStubs}})
  await flushPromises()
  const category=view.findAllComponents(SysDict).find(item=>item.props('code')==='oa_process_category')!
  const status=view.findAllComponents(SysDict).find(item=>item.props('code')==='common_status')!
  expect(category.props('modelValue')).toBeUndefined()
  expect(status.props('modelValue')).toBeUndefined()
  expect(category.props('options')).toBeUndefined()
  expect(dictionaries.oa_process_category.filter(category.props('filter')!)).toEqual([dictionaries.oa_process_category[1]])
  await button(view,'oa.draft').trigger('click')
  expect(api).not.toHaveBeenCalled()
  const entry = (key:string)=>view.get('input[aria-label="'+t(key)+'"]')
  await entry('oa.name').setValue(' Travel ')
  await entry('oa.processCode').setValue('TRAVEL')
  status.vm.$emit('update:modelValue',1)
  category.vm.$emit('update:modelValue','HR')
  const binding=view.getComponent(ProtocolChoice)
  expect(binding.props('modelValue')).toBeUndefined()
  binding.vm.$emit('update:modelValue','FORM_SCHEMA')
  await nextTick()
  const pickers=view.findAllComponents(OaPicker)
  expect(pickers.map(item=>item.props('kind'))).toEqual(['FORM','PRINT'])
  pickers[0].vm.$emit('update:modelValue','31')
  pickers[1].vm.$emit('update:modelValue','61')
  await flushPromises()
  expect(api.mock.calls[0][0]).toBe('/oa/definitions/forms/31/fields')
  await view.findAll('.t-tabs__nav-item').find(item=>item.text()===t('oa.node'))!.trigger('click')
  await button(view,'oa.access.EDIT').trigger('click')
  await view.get('[data-insert=APPROVAL]').trigger('click')
  await nextTick()
  await entry('oa.nodeName').setValue('Department')
  const choices=view.findAllComponents(ProtocolChoice).filter(item=>['oa_approval_mode','oa_empty_policy','oa_selector_type'].includes(item.props('code')))
  expect(choices.length).toBe(3)
  for(const item of choices) {
    expect(item.props('modelValue')).toBeUndefined()
    item.vm.$emit('update:modelValue',({oa_approval_mode:'AND',oa_empty_policy:'ADMIN',oa_selector_type:'SELF_SELECT'} as Record<string,string>)[item.props('code')])
  }
  await button(view,'oa.access.READONLY').trigger('click')
  const confirm=vi.spyOn(dialogs, 'confirmAction').mockRejectedValue('cancel')
  await button(view,'common.close').trigger('click')
  await flushPromises()
  expect(confirm).toHaveBeenCalledOnce()
  expect(view.emitted('close')).toBeUndefined()
  await button(view,'oa.validation').trigger('click')
  expect(MessagePlugin.success).toHaveBeenCalledWith(t('oa.valid'))
  await button(view,'oa.draft').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/oa/definitions',{method:'POST',body:expect.objectContaining({
    name:'Travel',code:'TRAVEL',category:'HR',bindingMode:'FORM_SCHEMA',formId:'31',printTemplateId:'61',status:1,nodes:[
      expect.objectContaining({type:'START',fieldPermissions:{reason:'EDIT'}}),
      expect.objectContaining({type:'APPROVAL',name:'Department',mode:'AND',selector:{type:'SELF_SELECT'},
        emptyPolicy:'ADMIN',fieldPermissions:{reason:'READONLY'}}),
      expect.objectContaining({type:'END'}),
    ],
  })})
  expect(view.emitted('saved')).toHaveLength(1)
})

it('loads a frozen version without editing affordances or requests for the current form',async()=>{
  api.mockResolvedValueOnce({version:start.version,fields,nodes:[{key:'start',type:'START',name:'Begin',fieldPermissions:{reason:'EDIT'}},
    {key:'finish',type:'END',name:'Finish'}]})
  const view=mount(Designer,{props:{id:'11',version:3},global:{stubs:designerStubs}})
  await flushPromises()
  expect(api.mock.calls.map(([url])=>url)).toEqual(['/oa/definitions/11/versions/3'])
  expect(view.text()).toContain('Reason')
  expect(button(view,'oa.draft')).toBeUndefined()
  expect(view.find('[data-insert]').exists()).toBe(false)
})

it('requires an eligible delegate, explicit status and increasing dates before sending UTC instants',async()=>{
  const statusOptions=dictionaries.common_status
  useSessionStore().dicts={common_status:statusOptions}
  const list={template:'<div><slot name="toolbar-actions"/></div>', setup:()=>({load:vi.fn()})}
  api.mockResolvedValue({items:[{id:'12',name:'Sam'}],page:1,pageSize:20,total:1})
  const view=mount(DelegateList,{global:{stubs:{...global.stubs,PagedRecords:list,SysDict:true,OaPicker:true,TDatePicker:true}}})
  await button(view,'common.add').trigger('click')
  const picker=view.getComponent(OaPicker)
  expect(picker.props('exclude')).toEqual(['10'])
  expect(picker.props('modelValue')).toBeUndefined()
  const status=view.getComponent(SysDict)
  expect(status.props('modelValue')).toBeUndefined()
  const dates=view.findAllComponents(TDatePicker)
  expect(dates).toHaveLength(2)
  for (const date of dates) expect(date.props('modelValue')).toBeUndefined()
  const save=async()=>{await button(view,'common.save').trigger('click');await flushPromises()}
  const writes=()=>api.mock.calls.filter(([,options])=>options?.method==='POST')
  await save()
  const from='2026-12-27T08:00:00+08:00', to='2026-12-28T08:00:00+08:00'
  status.vm.$emit('update:modelValue',1)
  dates[0].vm.$emit('update:modelValue',from)
  dates[1].vm.$emit('update:modelValue',to)
  picker.vm.$emit('update:modelValue','10')
  await save()
  picker.vm.$emit('update:modelValue','12')
  dates[1].vm.$emit('update:modelValue',from)
  await save()
  expect(view.text()).toContain(t('oa.deadline'))
  expect(writes()).toHaveLength(0)
  dates[1].vm.$emit('update:modelValue',to)
  await nextTick()
  expect(view.text()).not.toContain(t('oa.deadline'))
  dates[0].vm.$emit('update:modelValue',new Date(NaN))
  await save()
  expect(view.text()).toContain(t('oa.deadline'))
  expect(writes()).toHaveLength(0)
  dates[0].vm.$emit('update:modelValue',new Date(new Date(to).getTime()+60000))
  await save()
  expect(view.text()).toContain(t('oa.deadline'))
  expect(writes()).toHaveLength(0)
  dates[0].vm.$emit('update:modelValue',new Date(from))
  await nextTick()
  expect(view.text()).not.toContain(t('oa.deadline'))
  await save()
  expect(writes()).toEqual([['/oa/delegates',{method:'POST',body:expect.objectContaining({
    agentId:'12',status:1,startsAt:new Date(from).toISOString(),endsAt:new Date(to).toISOString(),
  })}]])
})

it('applies permission-checked instance operations with the instance revision',async()=>{
  api.mockResolvedValue(detail)
  const view=mount(ApprovalDetail,{props:{reference:{id:'1',context:'mine'}},global})
  await flushPromises()
  expect(button(view,'oa.withdraw')).toBeDefined()
  expect(button(view,'oa.again')).toBeUndefined()
  await button(view,'oa.remind').trigger('click')
  await button(view,'form.confirm').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/instances/1/remind',{method:'POST',body:{comment:null,version:9}})
})

it('restores permitted data only and never inherits the previous approvers on reapplication',async()=>{
  api.mockResolvedValueOnce({...start,selections:[{nodeKey:'a',name:'Director',type:'APPROVAL'}]})
  const view=mount(StartDialog,{props:{definitionId:'11',previous:{...detail,data:{name:'Trip',salary:'hidden'}}},
    global:{stubs:{...global.stubs,OaPicker:true}}})
  await flushPromises()
  expect(view.getComponent(OaPicker).props('modelValue')).toBeUndefined()
  await button(view,'oa.submit').trigger('click')
  await flushPromises()
  expect(view.text()).toContain(t('form.required', { label:'Director' }))
  expect(api).toHaveBeenCalledOnce()
  view.getComponent(OaPicker).vm.$emit('update:modelValue',['99'])
  await nextTick()
  api.mockResolvedValueOnce({})
  await button(view,'oa.submit').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/oa/instances',{method:'POST',body:{
    title:instance.title,definitionId:'11',processVersion:3,selections:{a:['99']},data:{name:'Trip'},
  }})
})

it('preserves history actions and labels across desktop and mobile table layouts', async () => {
  const internal='885239092219973'
  api.mockResolvedValue({items:[{id:internal,versionNo:3,name:'Travel',createdBy:internal,createdByName:internal}],page:1,pageSize:10,total:1})
  const view=mount(Versions,{attachTo:document.body,global,props:{definition:{id:'11',name:'Travel'}}})
  try {
    await flushPromises()
    const table=view.get<HTMLElement>('.responsive-table').element
    const resize=async(width:number,height:number,available:number) => {
      vi.stubGlobal('innerWidth',width)
      vi.stubGlobal('innerHeight',height)
      const rect=new DOMRect(0,100,available,360)
      table.getBoundingClientRect=()=>rect
      table.getClientRects=()=>[rect] as unknown as DOMRectList
      window.dispatchEvent(new Event('resize'))
      await vi.waitFor(()=>expect(table.classList.contains('record-list')).toBe(width===390),{interval:10})
      expect(table.textContent).toContain('Travel')
      expect(table.textContent).not.toContain(internal)
      const action=view.get('button[aria-label="'+t('oa.previewVersion')+'"]')
      expect(action.attributes('disabled')).toBeUndefined()
      await action.trigger('click')
    }
    await resize(1920,1080,780)
    await resize(390,844,320)
    await resize(1920,1080,780)
    expect(view.emitted('view')).toEqual([[3],[3],[3]])
    expect(api).toHaveBeenCalledTimes(1)
  } finally { view.unmount(); vi.unstubAllGlobals() }
})

it('uses task, instance and unread dictionaries in the correct approval tabs including false', async()=>{
  const session=useSessionStore()
  session.dicts={
    oa_task_state:[{value:'AFTER',label:'Waiting for a signer'}],
    oa_instance_state:[{value:'RETURNED',label:'Changes requested'}],
    oa_cc_unread:[{value:'false',label:'Seen'},{value:'true',label:'New'}],
  }
  api.mockResolvedValue({items:[],page:1,pageSize:10,total:0})
  const view=mount(ApprovalCenter,{props:{section:'tasks'},global})
  await flushPromises()
  await button(view,'oa.allTasks').trigger('click')
  await flushPromises()
  const filters=()=>view.findAllComponents(AdaptiveSelect).find(c=>c.props('ariaLabel')===t('common.status'))!
  expect(selectOptions(filters())).toMatchObject([{value:'AFTER',label:'Waiting for a signer'}])
  await button(view,'oa.copies').trigger('click')
  await flushPromises()
  const read=view.findAllComponents(AdaptiveSelect).find(c=>c.props('ariaLabel')===t('oa.readState'))!
  expect(selectOptions(read)).toMatchObject([{value:false,label:'Seen'},{value:true,label:'New'}])
  expect(read.props('modelValue')).toBeUndefined()
  await view.setProps({section:'instances'})
  await button(view,'menu.oa.instances').trigger('click')
  await flushPromises()
  expect(selectOptions(filters())).toMatchObject([{value:'RETURNED',label:'Changes requested'}])
})

it('does not leak actor identifiers, stale options or unrecognized action codes in the timeline',()=>{
  const id='885239092219973'
  const view=mount(ApprovalProgress,{props:{detail:{
    records:[{id:'2',action:'UNMAPPED_OA_ACTION',operatorId:id,operatorName:id,targetUserId:id,targetUserName:id}],
    tasks:[{id:'3',nodeName:'Review',assigneeId:id,assigneeName:id,status:'PENDING'}],
  }}})
  expect(view.get('.participant').text().replace(/\s+/g,' ')).toBe('— → —')
  expect(view.get('.record-head strong').text()).toBe('—')
  expect(view.text()).not.toMatch(/\d{15}|UNMAPPED_OA_ACTION/)
})

it('waits for the initial approval before opening the detail, then keeps the same panel on refresh', async () => {
  let resolve!: (value: typeof detail) => void
  api.mockImplementationOnce(() => new Promise(done => { resolve = done }))
  const view = mount(ApprovalDetail, { props:{reference:{context:'mine',id:instance.id}},
    global:{stubs:{teleport:true,ApprovalFields:true,ApprovalProgress:true,Comments:true}} })
  await flushPromises()
  expect(view.find('.page-dialog').exists()).toBe(false)
  resolve(detail)
  await flushPromises()
  const panel = view.get('.page-dialog.oa-detail').element
  expect(view.get('.doc-hero .oa-state.t-tag--primary[data-tone=info]').text()).toBe(t('oa.state.RUNNING'))
  api.mockImplementationOnce(() => new Promise(done => { resolve = done }))
  await button(view, 'common.refresh').trigger('click')
  expect(view.get('.page-dialog.oa-detail').element).toBe(panel)
  resolve(detail)
  await flushPromises()
  expect(view.get('.page-dialog.oa-detail').element).toBe(panel)
})
