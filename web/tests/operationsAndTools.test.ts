import dayjs from 'dayjs'
import { MessagePlugin, InputNumber as TInputNumber, DatePicker as TDatePicker, Table as TTable } from 'tdesign-vue-next'
import { selectOptions, tableColumn } from './controlQueries'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import * as dialogs from '../src/components/confirmAction'
import { queryClient } from '../src/utils/queryClient'
import { chooseFormat, actionName, clickAction } from './rowActions'
import { afterEach, beforeEach, expect, expectTypeOf, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, getActivePinia, setActivePinia } from 'pinia'
import ListPagination from '../src/components/ListPagination.vue'
import PagedRecords from '../src/components/PagedRecords.vue'
import { ApiError, request, saveBlob, type Row } from '../src/utils/apiClient'
import { contextMenu } from '../src/layout/contextMenu'
import type { Menu } from '../src/modules/tenancy/composables/sessionStore'
import { adminRoutes, canOpenRoute } from '../src/router/adminRouteRegistry'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import BusinessPrint from '../src/modules/reporting/components/BusinessPrint.vue'
import TemplateDesigner from '../src/modules/reporting/components/TemplateDesigner.vue'
import TaskExecutionHistory from '../src/modules/operations/components/TaskExecutionHistory.vue'
import SysDict from '../src/components/SysDict.vue'
import { keys as reportKeys, label as reportLabel, output, planOf, validPlan } from '../src/modules/reporting/model/reportPlan'
import ReportCriteria from '../src/modules/reporting/components/ReportCriteria.vue'
import ReportResults from '../src/modules/reporting/components/ReportResults.vue'
import ReportDesigner from '../src/modules/reporting/components/ReportDesigner.vue'
import DefinitionPage from '../src/modules/reporting/pages/DefinitionPage.vue'
import PrintSnapshot from '../src/modules/reporting/components/PrintSnapshot.vue'
import EventLogPage from '../src/modules/operations/pages/EventLogPage.vue'
import NotificationRulesPage from '../src/modules/collaboration/pages/NotificationRulesPage.vue'
import { ruleDraft, ruleFields, type Rule } from '../src/modules/collaboration/model/notificationRules'
import ChangeRecord from '../src/modules/operations/components/ChangeRecord.vue'
import OperationsPage from '../src/modules/operations/pages/OperationsPage.vue'
import RuntimeOverview from '../src/modules/operations/pages/RuntimeOverviewPage.vue'
import AppCatalog from '../src/modules/openapi/pages/AppCatalogPage.vue'
import DatabasePreviewPage from '../src/modules/devtools/pages/DatabasePreviewPage.vue'
import FormBuilderPage from '../src/modules/devtools/pages/FormBuilderPage.vue'
import { describeCron, retryCandidate, validCron, canRun, scheduleInput } from '../src/modules/operations/model/taskSchedule'
import AdaptiveTable from '../src/components/AdaptiveTable'
import { dateTime } from '../src/utils/displayFormatters'
import TaskMessage from '../src/modules/operations/components/TaskMessage.vue'
import schemaToolbar from '../src/modules/devtools/components/SchemaToolbar.vue?raw'
import recordsCss from '../src/assets/styles/records.css?raw'
import LogDetail from '../src/modules/operations/components/LogDetail.vue'
import SessionIp from '../src/modules/operations/components/SessionIp.vue'
import { PageDialog } from '../src/components/PageOverlays'
import { actionLabel, changes, changeLabel, changeValue, resourceLabel, taskLabel } from '../src/modules/operations/model/logPresentation'
import InterfaceDocs from '../src/modules/operations/pages/InterfaceDocsPage.vue'
import EmployeeSessions from '../src/modules/organization/components/EmployeeSessions.vue'
import GeneratorEditor from '../src/modules/devtools/components/GeneratorEditor.vue'
import CacheKeys from '../src/modules/operations/components/CacheKeys.vue'
import { cacheTypeLabel } from '../src/modules/operations/model/monitorFormat'
import SchemaBrowser from '../src/modules/operations/pages/SchemaBrowserPage.vue'
import DynamicFormDialog from '../src/components/DynamicFormDialog.vue'
import { reservedColumn, templateInput, foreignKeys, draftColumns, validConfig } from '../src/modules/devtools/composables/useCodePreview'
import type { AuditAddress, OnlineUser, paths } from '../src/types/v1.generated'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(), saveBlob: vi.fn(),
  collectPaginatedItems: async (get:(p:number,size:number)=>Promise<{ items:unknown[] }>) => (await get(1,100)).items,
  readPaginationConfiguration: (limits?: { defaultSize?: number }) => ({
    defaultSize: limits?.defaultSize ?? 20, maxSize: 100, sizes: [10,20,50,100],
  }),
}))
const api = vi.mocked(request as (path:string, options?:Row) => Promise<unknown>)
const id = '1234567890123456789'
const page = (...items:Row[]) => ({ items, total:items.length, page:1, pageSize:20 })
const dialog = { props:['modelValue'],template:'<div v-if="modelValue" class="modal"><slot/><slot name="footer"/></div>' }
const printDoc = JSON.stringify({panels:[{width:210,height:297,printElements:[]}]})
const serialize = vi.fn(() => printDoc)
const printNow = vi.fn()
const hipFrame = {
  name:'HiprintFrame',
  props:['layoutJson','printData','source','limits'], emits:['ready','changed'],
  mounted(){ (this as any).$emit('ready') },
  methods:{serialize, print:printNow}, template:'<div class="hip-stub"/>',
}
const global = { stubs:{ HiprintFrame:hipFrame, TableRightToolbar:true, ListPagination:true, PageDialog:dialog } }
const routes = {
  'report-datasets':'datasets.manage', reports:'report.view', 'print-templates':'print.view',
  'audit-logs':'audit.view', 'ops-monitor':'ops.view', 'ops-tasks':'ops.view',
  'online-users':'ops.view', 'open-api/apps':'openapi.view', 'open-api/calls':'openapi.view',
  'devtools/codegen':'ops.view', 'devtools/form-builder':'ops.view',
}
function button(view: VueWrapper, key:string) {
  const found = view.findAll('button').find(b => actionName(b) === t(key))
  if (!found) throw new Error(key + ' missing')
  return found
}
async function click(view:VueWrapper, key:string) {
  await clickAction(view,t(key))
  await flushPromises()
}
enableAutoUnmount(afterEach)
beforeEach(() => {
  queryClient.clear()
  setActivePinia(createPinia())
  const store = useSessionStore()
  store.current = { userId:'1', tenantId:'0',isSuperAdmin:true,tenant:{id:'0'}, permissions:[
    ...Object.values(routes),'ops.manage','report.manage','print.manage','openapi.manage',
  ] } as Identity
  localeState.code = 'en-US'
  store.dicts = {
    form_field_kind:[{value:'text',label:t('devtools.formBuilder.text')}],
    codegen_template_category:[{value:'CRUD',label:'Single table'}, {value:'TREE',label:'Tree'}, {value:'SUB',label:'Master and detail'}],
    task_schedule_mode:[{value:'CRON',label:'Cron'},{value:'INTERVAL',label:'Interval'}],task_misfire_policy:[{value:'SKIP',label:'Skip'}],
    print_paper_size:[{value:'A4',label:'A4'}],print_orientation:[{value:'PORTRAIT',label:'Portrait'}],
    common_status:[{ value:'1',label:'Enabled' }], codegen_control_type:[{ value:'Input',label:'Text',isDefault:true }],
    codegen_query_type:[{ value:'EQ',label:'Equals',isDefault:true }] }
  api.mockReset()
  vi.stubGlobal('matchMedia', () => ({ matches:false, addEventListener() {}, removeEventListener() {} }))
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
})
afterEach(() => {
  localeState.code = 'zh-CN'
  MessagePlugin.closeAll()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})
it('protects all eleven routes and uses the binary report contract', () => {
  expectTypeOf<paths[`/api/v1/reports/{id}/export`]['post']['responses'][200]['content']['text/csv']>().toEqualTypeOf<Blob>()
  for (const [path,permission] of Object.entries(routes)) {
    const meta = adminRoutes.find(r => r.path === path)!.meta!
    expect(meta.permission).toBe(permission)
    expect(canOpenRoute(meta,code => code === permission)).toBe(true)
    expect(canOpenRoute(meta,()=>false)).toBe(false)
    expect(t(meta.titleKey!)).not.toBe(meta.titleKey)
  }
})
it('uses local English titles for built-ins without overriding custom translations', () => {
  const item: Menu = { id, code:'audit-logs', routePath:'/audit-logs', visible:true, title:'审计日志', sortNo:1,
    menuType:'ROUTE', superAdminOnly:true, builtIn:true }
  const label = () => contextMenu([item],true,() => true)[0].label
  expect(label()).toBe(t('monitor.audit'))
  item.titleKey = 'monitor.audit'
  item.title = 'Team journal'
  expect(label()).toBe('Team journal')
  item.hasCustomTranslation = true
  item.title = '审计日志'
  expect(label()).toBe('审计日志')
})
const searchDataset = {sourceType:'organization',filters:[{key:'keyword',label:'Search',options:null}]}
it('only shows authorized report criteria and never renders unresolved organization IDs', () => {
  const dataset = {sourceType:'org_staff_summary',filters:[{key:'orgId',label:'Organization'}]}
  const view = mount(ReportCriteria,{global,props:{dataset,orgs:[{id}],modelValue:{orgId:id,status:'ENABLED'}}})
  expect(view.findAll('.criteria label')).toHaveLength(1)
  expect(selectOptions(view.getComponent(AdaptiveSelect))[0].label).toBe('—')
  expect(view.text()).not.toContain(id)
  view.unmount()
})
it('keeps the server labels for the organization selector and department text filter distinct',()=>{
  const dataset={sourceType:'notices',filters:[{key:'orgId',label:'Organization'},{key:'department',label:'Organization name (text)'}]}
  const view=mount(ReportCriteria,{global,props:{dataset,modelValue:{}}})
  expect(view.findAll('label').map(field=>field.text())).toEqual([expect.stringContaining('Organization'),'Organization name (text)'])
  expect(view.find('input[aria-label="Organization name (text)"]').exists()).toBe(true)
})
it.each([
  ['zh-CN','所属组织','组织名称（文本）'],
  ['en-US','Organization','Organization name (text)'],
])('uses distinct report organization labels and keeps the entire selected name available in %s', (language,organization,text) => {
  localeState.code = language
  const fields = [{key:'id',label:'ID'},{key:'orgId',label:organization},{key:'department',label:text}]
  const name = '杭州澄海文化展览运营中心'
  const dataset = { fields,filters:fields }
  expect(reportKeys(dataset).map(k=>reportLabel(k,fields))).toEqual([organization,text])
  expect(reportLabel('orgId')).toBe(organization)
  expect(reportLabel('department')).toBe(text)
  expect(reportLabel('department',[{key:'department',label:organization}])).toBe(text)
  expect(reportLabel('orgId',[{key:'orgId',label:'Custom organization'}])).toBe('Custom organization')
  const view = mount(ReportCriteria,{global,props:{dataset,orgs:[{id,name}],modelValue:{orgId:id}}})
  expect(view.findAll('label').map(field=>field.text())).toEqual([expect.stringContaining(organization),text])
  expect(view.getComponent(AdaptiveSelect).attributes('title')).toBe(name)
  expect(view.text()).not.toContain(id)
  const designer=mount(ReportDesigner,{global,props:{dataset,pending:false}})
  const lists=designer.findAllComponents(AdaptiveSelect).filter(s=>s.props('multiple') && selectOptions(s).length)
  expect(lists.map(list=>selectOptions(list).map(o=>o.label))).toEqual([[organization,text],[organization,text]])
})
it('uses server filter choices in order while keeping the report wire values', async () => {
  useSessionStore().dicts = {common_status:[{value:'2',label:'Paused'},{value:'1',label:'Available'}]}
  const dataset = {sourceType:'organization',fields:[{key:'status'}], filters:[{key:'status',label:'Account state',options:[{value:'DISABLED',label:'Paused here'},{value:'ENABLED',label:'Available here'}]}]}
  api.mockResolvedValueOnce({rows:[{status:'ENABLED'}],columns:[{key:'status'}],page:1,pageSize:20,total:1})
  const view = mount(ReportResults,{global,props:{report:{id,name:'Team'},orgs:[],dataset}})
  await flushPromises()
  const options = selectOptions(view.getComponent(AdaptiveSelect))
  expect(options.map(o=>[o.value,o.label])).toEqual([['DISABLED','Paused here'],['ENABLED','Available here']])
  expect(view.text()).toContain('Available')
  view.unmount()
})
it('labels report enums using the dataset and masks unknown codes without changing ordinary text',async()=>{
  const rows=[{status:'PUBLISHED',noticeType:'BULLETIN',priority:'URGENT',employeeStatus:'OLD',title:'PUBLISHED'}]
  const dataset={sourceType:'notices',filters:[
    {key:'status',label:'Status',options:[{value:'PUBLISHED',label:'Released'}]},
    {key:'noticeType',label:'Type',options:[{value:'BULLETIN',label:'Public notice'}]},
    {key:'priority',label:'Priority',options:[]},
  ]}
  api.mockResolvedValueOnce({rows,columns:Object.keys(rows[0]).map(key=>({key})),page:1,pageSize:20,total:1})
  const view=mount(ReportResults,{global,props:{report:{id,name:'Team'},orgs:[],dataset}})
  await flushPromises()
  expect(view.findAll('.t-table tbody td').map(cell=>cell.text())).toEqual(['Released','Public notice','—','—','PUBLISHED'])
  view.unmount()
})
it('localizes report statuses without changing returned codes or unrelated columns', async () => {
  const rows = [{status:'ENABLED',employeeStatus:'ACTIVE',name:'ACTIVE'},
    {status:'DISABLED',employeeStatus:'PROBATION'}, {employeeStatus:'RESIGNED'}]
  api.mockResolvedValueOnce({rows,columns:['name','status','employeeStatus'].map(key=>({key})),page:1,pageSize:20,total:3})
  const view=mount(ReportResults,{global,props:{report:{id,name:'Team'},orgs:[]}})
  await flushPromises()
  for (const label of ['Enabled','Disabled','Active','Probation','Resigned','ACTIVE']) expect(view.text()).toContain(label)
  expect(rows[0].status).toBe('ENABLED')
})
it('renders empty role and employment cells as dashes and preserves actual zero values and raw data', async () => {
  const rows = [{roles:' ',employeeStatus:'',count:0},{roles:null,employeeStatus:'  ',count:1}]
  api.mockResolvedValueOnce({rows,columns:['roles','employeeStatus','count'].map(key=>({key})),page:1,pageSize:20,total:2})
  const view=mount(ReportResults,{global,props:{report:{id,name:'Team'},orgs:[]}})
  await flushPromises()
  expect(view.findAll('.t-table tbody td').map(cell => cell.text())).toEqual(['—','—','0','—','—','1'])
  expect(rows[0]).toEqual({roles:' ',employeeStatus:'',count:0})
})
it('lets the server size reports and retains an explicit choice across filters and retries', async () => {
  const data = { page:1, pageSize:150, total:350, rows:[], summary:{} }
  api.mockResolvedValueOnce(data).mockResolvedValueOnce({ ...data, pageSize:50 })
    .mockResolvedValueOnce({ ...data, pageSize:50, page:2 })
    .mockRejectedValueOnce(new Error(t('error.REPORT_BUDGET_EXCEEDED')))
    .mockResolvedValueOnce({ ...data, pageSize:50 })
  const view = mount(ReportResults,{ global, props:{ report:{id,name:'Team'}, orgs:[], dataset:searchDataset } })
  await flushPromises()
  expect(api.mock.calls[0][1]?.body).not.toHaveProperty('pageSize')
  const pager = view.getComponent(ListPagination)
  expect(pager.props('size')).toBe(150)
  expect(pager.props('pagination')?.maxSize).toBeGreaterThanOrEqual(150)
  pager.vm.$emit('size',50)
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[1]?.body).toMatchObject({ page:1, pageSize:50 })
  pager.vm.$emit('change',2)
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[1]?.body).toMatchObject({ page:2, pageSize:50 })
  await view.get('form input').setValue('QA')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(view.text()).toContain(t('error.REPORT_BUDGET_EXCEEDED'))
  expect(button(view,'common.export').attributes('disabled')).toBeDefined()
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[1]?.body).toMatchObject({ page:1, pageSize:50, filters:{keyword:'QA'} })
})
it('shows server-wide totals and prevents exporting a stale filter snapshot', async () => {
  const data = { scopeLabel:'Current team', asOfTime:'2026-12-12T10:00:00Z',
    summary:{ totalAccounts:721, enabledAccounts:710, disabledAccounts:11, deptCount:60 },
    rows:[{ orgName:'QA', totalAccounts:1 }], total:60, page:1, pageSize:20 }
  const blob = new Blob(['test'])
  api.mockResolvedValueOnce(data).mockResolvedValueOnce(data).mockResolvedValueOnce(blob)
  const view = mount(ReportResults,{ global, props:{ report:{id,code:'team',name:'Team'}, orgs:[], dataset:searchDataset } })
  expect(button(view,'common.export').attributes('disabled')).toBeDefined()
  await flushPromises()
  expect(view.text()).toContain('721')
  expect(view.text()).toContain('Current team')
  await view.get('form input').setValue(' QA ')
  expect(view.text()).toContain(t('insights.changed'))
  expect(button(view,'common.export').attributes('disabled')).toBeDefined()
  await view.get('form').trigger('submit')
  await flushPromises()
  await chooseFormat(view,t('reports.export'))
  expect(api).toHaveBeenLastCalledWith('/reports/'+id+'/export',{ method:'POST', body:{ filters:{ keyword:'QA' }, format:'csv' }, blob:true })
  expect(saveBlob).toHaveBeenCalledWith(blob,'team.csv')
  let finish!: (file: Blob) => void
  api.mockImplementationOnce(() => new Promise(resolve => { finish = resolve }))
  await chooseFormat(view,t('sheets.excel'))
  expect(button(view,'common.export').classes()).toContain('t-is-loading')
  expect(button(view,'common.export').attributes('disabled')).toBeDefined()
  expect(api).toHaveBeenLastCalledWith('/reports/'+id+'/export',{method:'POST',body:{filters:{keyword:'QA'},format:'xlsx'},blob:true})
  finish(blob)
  await flushPromises()
  expect(button(view,'common.export').attributes('disabled')).toBeUndefined()
  expect(saveBlob).toHaveBeenCalledWith(blob,'team.xlsx')
})
it.each([
  ['report-datasets',{sourceType:'organization',columnsJson:'[]',description:'fields'}],
  ['reports',{datasetId:'103',configJson:'{"groupBy":["name"]}'}],
  ['print-templates',{layoutJson:printDoc,category:'SALE',orientation:'PORTRAIT',paperSize:'A4'}],
] as const)('keeps the source definition when toggling %s',async (resource, fields) => {
  const path = '/' + resource
  const row = { id, name:'Sales', code:'sales', status:1, version:8 }
  api.mockImplementation(async url => url.endsWith('/source-options') ? [] : url===path ? page(row) : url===path+'/'+id
    ? {...row,...fields,grantedTenantIds:['101'],binding:{type:'ORDER'}} : {})
  const view = mount(DefinitionPage,{global,props:{resource}})
  await flushPromises()
  await view.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith(path+'/'+id,{method:'PUT',body:{
    name:row.name,code:row.code,status:2,version:8,...fields,
  }})
})
it('uses placeholders for missing table values and keeps zero and false visible', async () => {
  api.mockResolvedValueOnce(page({id, name:'', code:' \t ', remark:null, count:0, enabled:false, createdAt:'  ', status:' '}))
  const labels = {name:'common.name',code:'common.code',remark:'platform.remark',count:'monitor.keys',enabled:'common.enable',createdAt:'monitor.createdAt',status:'common.status'}
  const view = mount(PagedRecords,{global,props:{title:'common.name',path:'/reports',labels}})
  await flushPromises()
  expect(view.findAll('tbody tr:first-child td').map(cell=>cell.text())).toEqual(['—','—','—','0','false','—','—'])
})
it.each(['en-US','zh-CN'])('limits the dataset access description to the current tenant in %s',async language=>{
  localeState.code = language
  const store = useSessionStore()
  store.current = {...store.current!,tenantId:id,isSuperAdmin:false,tenant:{...store.tenant!,id}}
  const row = {id, name:'Local',code:'local',grantConfigured:false,grantedTenantIds:[],status:1}
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce([]).mockResolvedValueOnce(row).mockResolvedValueOnce([{id,name:'Studio',code:'studio'}])
  const view = mount(DefinitionPage,{global,props:{resource:'report-datasets'}})
  await flushPromises()
  expect(view.text()).toContain(language==='en-US' ? 'Current tenant only' : '仅当前租户可用')
  await click(view,'reports.tenantGrant')
  expect(view.get('.modal').text()).toContain(t('insights.publicHint'))
  expect(view.get('.modal').text()).toContain(t('wave.grantHint'))
  expect(view.text()).not.toMatch(/全部企业|全部租户|all tenants/i)
})
it('restores the exact tenant IDs before replacing grants without extra fields', async () => {
  const row = { id, name:'People', code:'staff', grantedTenantIds:['15'], status:1 }
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce([]).mockResolvedValueOnce(row).mockResolvedValueOnce([{id:'15',name:'Buyer',code:'buyer'}])
    .mockResolvedValueOnce(row).mockResolvedValueOnce(page(row))
  const view = mount(DefinitionPage,{ global, props:{resource:'report-datasets'} })
  await flushPromises()
  await click(view,'reports.tenantGrant')
  expect(view.get('.modal').text()).toContain('Buyer')
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/report-datasets/'+id+'/grants',{ method:'PUT',body:{ tenantIds:['15'] } })
})
it('saves visual edits with the original version before publishing a snapshot', async () => {
  const row = { id, name:'Ticket', code:'ticket', status:1, paperSize:'A4', orientation:'PORTRAIT',
    layoutJson:printDoc, version:7 }
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce({maxWidth:1300,maxHeight:1400,maxElements:5,maxTextLength:100,systemVariables:['actor.name']})
    .mockResolvedValueOnce(row).mockResolvedValueOnce([]).mockResolvedValueOnce({...row,version:8})
    .mockResolvedValueOnce(page(row)).mockResolvedValueOnce({publishedVersion:2}).mockResolvedValueOnce(page(row))
  const view = mount(DefinitionPage,{ global, props:{ resource:'print-templates' } })
  await flushPromises()
  await click(view,'common.edit')
  const layoutJson = printDoc
  const blocked = () => !window.dispatchEvent(new Event('beforeunload',{cancelable:true}))
  expect(blocked()).toBe(false)
  const designer = view.getComponent({name:'HiprintFrame'})
  const edit = printDoc.replace('"width":210','"width":200')
  serialize.mockReturnValueOnce(edit)
  designer.vm.$emit('changed')
  await flushPromises()
  expect(designer.props('layoutJson')).toBe(edit)
  expect(blocked()).toBe(true)
  designer.vm.$emit('changed')
  expect(blocked()).toBe(false)
  await view.get('.modal form input').setValue('Ticket updated')
  expect(blocked()).toBe(true)
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  expect(blocked()).toBe(false)
  expect(api).toHaveBeenCalledWith('/print-templates/'+id,{ method:'PUT', body:expect.objectContaining({version:7,layoutJson}) })
  expect(serialize).toHaveBeenCalled()
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValueOnce(undefined)
  await view.findAll('.print-actions > button')[2].trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/print-templates/'+id+'/publish',{method:'POST'})
})
it('renders canonical previews and prints immutable version layouts', async () => {
  const row = { id, name:'Ticket', layoutJson:printDoc }
  printNow.mockClear()
  api.mockResolvedValueOnce({ layoutJson:printDoc, printData:{name:'Avery'}, orientation:'PORTRAIT' })
  const view = mount(PrintSnapshot,{global,props:{row,history:false}})
  await flushPromises()
  expect(api).not.toHaveBeenCalled()
  expect(view.get<HTMLTextAreaElement>('textarea').element.value).toBe('')
  expect(view.get('textarea').attributes('placeholder')).toBe('{"title": "..."}')
  expect(view.get('[role="status"]').text()).toContain(t('wave.render'))
  expect(view.find('.hip-stub').exists()).toBe(false)
  await click(view,'common.preview')
  expect(api).toHaveBeenCalledWith('/print-templates/'+id+'/preview',{ method:'POST',body:{ sampleData:undefined, layoutJson:row.layoutJson } })
  expect(view.getComponent({name:'HiprintFrame'}).props('printData')).toEqual({name:'Avery'})
  await click(view,'printing.print')
  expect(printNow).toHaveBeenCalledOnce()
  api.mockResolvedValueOnce(page({id:'19',versionNo:2,publishedByName:'Publisher',layoutJson:printDoc}))
  const history = mount(PrintSnapshot,{global,props:{row,history:true}})
  await flushPromises()
  expect(history.text()).toContain('Publisher')
  expect(history.findComponent(ListPagination).exists()).toBe(true)
  expect(history.text()).not.toContain(printDoc)
  await history.get('.t-table tbody button').trigger('click')
  expect(history.getComponent({name:'HiprintFrame'}).props('layoutJson')).toBe(printDoc)
  expect(history.findComponent(ListPagination).exists()).toBe(false)
  expect(history.find('.t-table').exists()).toBe(false)
  await click(history,'printing.print')
  expect(printNow).toHaveBeenCalledTimes(2)
  const loaded = api.mock.calls.length
  await click(history,'insights.history')
  expect(history.get('.t-table').text()).toContain('Publisher')
  expect(history.findComponent(ListPagination).exists()).toBe(true)
  expect(history.findComponent({ name:'HiprintFrame' }).exists()).toBe(false)
  expect(api).toHaveBeenCalledTimes(loaded)
})
it('renders only on demand and rejects non-object JSON without sending a request',async()=>{
  const row = { id, name:'Ticket', layoutJson:printDoc }
  api.mockResolvedValue({layoutJson:printDoc,printData:{title:'Test'}})
  const view=mount(PrintSnapshot,{global,props:{row,history:false}})
  const input=view.get('textarea')
  for(const invalid of ['null','[1,2]','3','false','"text"','{bad']) {
    await input.setValue(invalid)
    await click(view,'common.preview')
    expect(view.text()).toContain(t('insights.json'))
    expect(api).not.toHaveBeenCalled()
  }
  for(const [raw,expected] of [['   ',undefined],['{}',{}],[' {"title":"Test"} ',{title:'Test'}]] as const) {
    await input.setValue(raw)
    await click(view,'common.preview')
    expect(api.mock.calls.at(-1)?.[1]?.body.sampleData).toEqual(expected)
    expect(view.find('.hip-stub').exists()).toBe(true)
  }
  expect(api).toHaveBeenCalledTimes(3)
})
it('requires confirmation, blocks the current session and hides write controls from viewers', async () => {
  const rows = page({sid:'a', account:'Me', isCurrent:true},{sid:'b',account:'Member',isCurrent:false})
  api.mockResolvedValueOnce(rows).mockResolvedValueOnce(true).mockResolvedValueOnce(rows).mockResolvedValueOnce(rows)
  const view = mount(OperationsPage,{global, props:{online:true}})
  await flushPromises()
  const buttons = view.findAll('button').filter(b => actionName(b) === t('operations.onlineUsers.end'))
  expect(buttons[0].attributes('disabled')).toBeDefined()
  await buttons[1].trigger('click')
  await flushPromises()
  expect(dialogs.confirmAction).toHaveBeenCalledOnce()
  expect(api).toHaveBeenCalledWith('/ops/online-users/b/kick',{method:'POST'})
  const store = useSessionStore()
  store.current = { ...store.current!, permissions:['ops.view'] }
  const readonly = mount(OperationsPage,{global, props:{online:true}})
  await flushPromises()
  expect(readonly.findAll('button').some(b => actionName(b) === t('operations.onlineUsers.end'))).toBe(false)
})
it.each(['zh-CN','en-US'])('定时任务耗时与执行范围完整显示，默认列不超过桌面内容宽度（%s）', async language => {
  localeState.code=language
  api.mockResolvedValueOnce(page(
    {id:'41',name:'Scheduled notice publication',lastDurationMs:35,instanceLocal:false,status:1},
    {id:'42',name:'Scheduler heartbeat',lastDurationMs:1,instanceLocal:true,status:1},
  ))
  const view=mount(OperationsPage,{global})
  await flushPromises()
  const duration=tableColumn(view,'lastDurationMs')
  const scope=tableColumn(view,'instanceLocal')
  expect(duration.title).toBe(t('monitor.duration'))
  expect(scope.title).toBe(t('wave.scope'))
  expect(Number(duration.width)).toBeGreaterThanOrEqual(116)
  expect(Number(scope.width)).toBeGreaterThanOrEqual(148)
  expect(scope.ellipsis).toBe(false)
  for(const label of [t('wave.local'),t('wave.cluster')]) {
    const cell=view.findAll('tbody td').find(item=>item.text()===label)
    expect(cell).toBeDefined()
    expect(cell!.find('.t-text-ellipsis').exists()).toBe(false)
  }
  const columns=view.getComponent(TTable).props('columns')!
  expect(columns.some(col=>col.colKey==='code')).toBe(false)
  const required=columns.reduce((sum,col)=>sum+Math.max(Number(col.width ?? 0),Number(col.minWidth ?? 0)),0)
  expect(required).toBeLessThanOrEqual(1634)
})
it.each([[1,3],[2,1],[3,1]])('toggles schedule status %i to %i independently of pause',async (status,next) => {
  api.mockResolvedValue(page({id,name:'Scan',status,version:8}))
  const view = mount(OperationsPage,{global})
  await flushPromises()
  expect(view.get('.row-status-switch').classes().includes('t-is-checked')).toBe(status===1)
  if (status===2) expect(view.text()).toContain(t('wave.paused'))
  await view.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/ops/tasks/'+id+'/status',{ method:'PUT',body:{status:next,version:8} })
})
it('triggers a task and sends its current version for status updates',async () => {
  const row = {id, name:'Scan',canTrigger:true,status:1,version:2}
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce({ lastMessage:'OK' })
    .mockResolvedValueOnce(page({...row,version:3})).mockResolvedValueOnce({}).mockResolvedValueOnce(page())
  const view = mount(OperationsPage,{global})
  await flushPromises()
  await click(view,'operations.schedule.run')
  await click(view,'wave.pause')
  expect(api).toHaveBeenCalledWith('/ops/tasks/'+id+'/trigger',{ method:'POST' })
  expect(api).toHaveBeenCalledWith('/ops/tasks/'+id+'/status',{ method:'PUT',body:{ status:2,version:3 } })
})
it('displays UTC log timestamps locally and keeps explicit offsets when filtering',async () => {
  const createdAt = '2026-10-03T23:15:00+00:00'
  api.mockResolvedValueOnce(page({ id, createdAt, logType:'LOGIN' })).mockResolvedValueOnce(page())
  const view = mount(EventLogPage,{global})
  await flushPromises()
  const local = new Date(createdAt)
  const clock = [local.getHours(), local.getMinutes(), local.getSeconds()].map(n=>String(n).padStart(2,'0')).join(':')
  expect(view.text()).toContain(clock)
  const [from,to] = view.findAllComponents(TDatePicker)
  expect(from.props('valueType')).toBe('Date')
  const dates = [new Date(2026,9,4,7,15),new Date(2026,9,4,8,15)]
  const [start,end] = dates.map(date=>dayjs(date).format('YYYY-MM-DDTHH:mm:ssZ'))
  const range = {from:start,to:end}
  from.vm.$emit('update:modelValue', dates[0])
  to.vm.$emit('update:modelValue', dates[1])
  await view.get('form.toolbar').trigger('submit')
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[1]?.query).toMatchObject(range)
})
async function setRecordWidth(view: VueWrapper, width: number) {
  const table = view.get<HTMLElement>('.responsive-table').element
  const rect = new DOMRect(0,289,width,553)
  table.getBoundingClientRect = () => rect
  table.getClientRects = () => [rect] as unknown as DOMRectList
  window.dispatchEvent(new Event('resize'))
  await vi.waitFor(() => expect(table.classList.contains('record-list')).toBe(width < Number(table.dataset.cardBelow || 680)))
}
it.each([true,false])('fits the entire IP region before the fixed audit actions in a 1634px viewport (trace %s)',async trace=>{
  const store = useSessionStore()
  store.current!.permissions = trace ? ['audit.view'] : []
  api.mockResolvedValueOnce(page({id,logType:'OPERATION',ipRegion:'Hangzhou',isIntranet:false}))
  const view = mount(EventLogPage,{global,attachTo:document.body})
  await flushPromises()
  const columns = view.getComponent(TTable).props('columns')!
  const region = columns.findIndex(col=>col.colKey==='ipRegion')
  expect(region).toBeGreaterThan(0)
  expect(columns.at(-1)?.fixed).toBe('right')
  expect(columns[region+1].colKey).toBe('isIntranet')
  expect(view.get('tbody .boolean-tag.t-tag--default.t-tag--light-outline:not(.t-size-s)').text()).toBe(t('common.no'))
  // TDesign uses a 100px fallback when the overflowing table has a column with no explicit width.
  const width = (col:typeof columns[number])=>Math.max(Number(col.width ?? 100),Number(col.minWidth ?? 0))
  const leading = columns.slice(0,region+1).reduce((sum,col)=>sum+width(col),0)
  expect(leading + width(columns.at(-1)!)).toBe(1634)
  expect(columns.reduce((sum,col)=>sum+width(col),0)).toBeGreaterThan(1634)
  expect(view.get('tbody').text()).toContain('Hangzhou')
  const sizes = () => view.getComponent(TTable).props('columns')!.map(col=>[col.colKey,col.width,col.minWidth,col.fixed])
  const desktop = sizes()
  await setRecordWidth(view,358)
  expect(sizes().at(-1)?.[3]).toBeUndefined()
  await setRecordWidth(view,1634)
  expect(sizes()).toEqual(desktop)
})
it.each([
  {runtime:false,language:'zh-CN',tenantName:'星河科技'},
  {runtime:true,language:'en-US',tenantName:'Xinghe Technologies'},
  {runtime:true,language:'zh-CN',tenantName:null},
  {runtime:false,language:'en-US',tenantName:'   '},
])('renders tenant names and keeps only the diagnostic trace across log views ($language, runtime $runtime)',async({language,runtime,tenantName})=>{
  localeState.code=language
  const tenantId='885239092219973', actor='885239092219974', target='885239092219975'
  const traceId='trace-885239092219976'
  const row={id,tenantId,tenantName,traceId,operatorAccount:'alex',operatorId:actor,targetTenantId:target,
    logType:runtime?'RUNTIME':'OPERATION',level:'INFO',source:'LIVE',action:'UPDATE',resource:'Users',
    httpMethod:'PUT',requestPath:'/api/v1/users/'+actor,detail:'updated '+target,
    changesJson:JSON.stringify([{entity:'User',id:actor,entityLabel:'Alex',field:'orgId',before:target,after:tenantId,afterLabel:'Sales'}])}
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce(row).mockResolvedValueOnce({logs:[row]})
  const view=mount(EventLogPage,{global,props:{runtime}})
  await flushPromises()
  expect(view.get('thead').text()).toContain(t('space.tenant'))
  expect(view.get('thead').text()).not.toContain(t('monitor.tenantId'))
  await click(view,'common.detail')
  expect(api).toHaveBeenCalledWith('/audit/logs/'+id)
  const detail=view.get('.modal')
  expect(detail.text()).toContain(t('space.tenant')+' · '+(tenantName?.trim()||'—'))
  expect(detail.text()).toContain('Alex')
  expect(detail.text()).toContain('Sales')
  expect(detail.text()).not.toContain(t('audit.logId'))
  await click(view,'logs.correlate')
  expect(api).toHaveBeenCalledWith('/audit/correlations/'+traceId)
  for(const part of [view.get('tbody'),detail,view.findAll('.modal').at(-1)!]){
    expect(part.text()).toContain(tenantName?.trim()||'—')
    expect(part.text()).toContain(traceId)
    expect(part.text()).toContain('/api/v1/users/{id}')
    for(const key of [id,tenantId,actor,target]){
      expect(part.text()).not.toContain(key)
      expect(part.findAll('[title]').some(el=>el.attributes('title')?.includes(key))).toBe(false)
    }
  }
})
it.each(['zh-CN','en-US'])('uses matching labels throughout audit lists, details and correlated entries in %s', async language => {
  localeState.code = language
  const row = {id,logType:'OPERATION',traceId:'t1',action:'UPDATEFEATURES',resource:'Tenants',ipRegion:'内网',isIntranet:true}
  const changesJson = JSON.stringify([{entity:'TenantFeatureGrantHistory',field:'packageId',before:'1',after:'2'}])
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce({
    logs:[{...row,statusCode:200,httpMethod:'  ',requestPath:'',durationMs:0,ip:'  ',source:'LIVE',detail:'OK'}],
    tasks:[{id,taskCode:'notice_publish',status:'SUCCESS',message:'OK',durationMs:0}],
  }).mockResolvedValueOnce({...row,changesJson})
  const view = mount(EventLogPage,{global})
  await flushPromises()
  expect(view.get('tbody .log-action').text()).toBe(t('audit.updateFeatures'))
  expect(view.get('tbody').text()).toContain(t('monitor.intranet'))
  await click(view,'logs.correlate')
  const related = view.get('.modal')
  const cells = related.get('.related-logs tbody tr').findAll('td').map(cell=>cell.text())
  expect(cells.slice(2,4)).toEqual(['—','200'])
  expect(cells).toEqual(expect.arrayContaining(['200','0 ms',t('audit.online'),'—',t('audit.updateFeatures'),t('platform.tenants.title'),t('status.SUCCESS')]))
  expect(related.text()).not.toMatch(/·\s*·|\bOK\b|UPDATEFEATURES/)
  await related.findAll('.t-tabs__nav-item')[1].trigger('click')
  expect(related.get('.related-tasks').text()).toContain(t('status.SUCCESS'))
  expect(related.get('.related-tasks').text()).not.toMatch(/notice_publish|\bOK\b/)
  await click(view,'common.detail')
  const detail = view.findAll('.modal').find(m=>m.find('.audit-changes').exists())!
  expect(detail.text()).toContain(t('audit.updateFeatures'))
  expect(detail.text()).toContain(t('platform.grantHistory.title'))
  expect(detail.text()).not.toContain('TenantFeatureGrantHistory')
})
it.each(['zh-CN','en-US'])('localizes audit actions across lists, details and request correlations in %s', async language => {
  localeState.code = language
  const cases = [
    ['PREVIEWEDIT','Notices','预览编辑','Preview edits','公告','Announcements'],
    ['SYNC','Devtools','同步','Sync','开发工具','Developer tools'],
    ['IMPORT','Devtools','导入','Import','开发工具','Developer tools'],
    ['TRIGGER','Operations','手动触发','Trigger manually','运维操作','System operations'],
    ['STATUS','Operations','状态变更','Change status','运维操作','System operations'],
    ['RESET','Rbac','重置密码','Reset credentials','组织与权限','Organization and access'],
    ['READALL','Notifications','全部已读','Mark all as read','站内通知','Notifications'],
    ['REGION_AMAP_SYNC','Regions','从高德同步','Sync from Amap','行政区划','Administrative regions'],
  ] as const
  const logs = cases.map(([action,resource],index) => ({
    id:String(index + 1), logType:'OPERATION', traceId:'trace1', action, resource,
  }))
  api.mockResolvedValueOnce(page(...logs)).mockResolvedValueOnce({logs})
  const view = mount(EventLogPage,{global})
  await flushPromises()
  await click(view,'logs.correlate')
  const detail = mount(LogDetail,{global,props:{log:logs[0],base:'/audit',allowIp:false}})
  for (const [index,[action,resource,zhAction,enAction,zhResource,enResource]] of cases.entries()) {
    const actionText = language === 'zh-CN' ? zhAction : enAction
    const resourceText = language === 'zh-CN' ? zhResource : enResource
    expect(view.findAll('tbody .log-action')[index].text()).toBe(actionText)
    expect(changeValue('action',action)).toBe(actionText)
    await detail.setProps({log:logs[index]})
    for (const entry of [view.get('.modal').findAll('.related-logs tbody tr')[index],detail.get('.detail')]) {
      expect(entry.get('.log-action').text()).toBe(actionText)
      expect(entry.get('.log-resource').text()).toBe(resourceText)
      expect(entry.find(`[title="${action}"], [title="${resource}"]`).exists()).toBe(false)
    }
  }
})
it.each(['zh-CN','en-US'])('distinguishes shared controller actions and localizes signed routes in %s', language=>{
  localeState.code = language
  for (const [resource, action] of [
    ['Archive','RESET'], ['Parameters','RESET'], ['Languages','RESET'], ['Languages','RESTORE'],
    ['ReportDatasets','RESET'], ['NotificationTemplates','RESET'], ['NotificationRules','RESET'],
    ['Operations','RESETTASK'], ['OpenPolicies','RESETDEFAULTS'], ['OpenPolicies','RESET'],
    ['Dict','RESETITEM'], ['Regions','RESET'],
  ]) expect(actionLabel(action,resource)).toBe(t('workspace.reset'))
  for (const resource of ['Users','Account','EmployeeAccount'])
    expect(actionLabel('RESET',resource)).toBe(t('accounts.resetCredentials'))
  for (const action of ['RESTORE','RESTOREBATCH']) expect(actionLabel(action,'Files')).toBe(t('files.restoreFile'))
  expect(actionLabel('READ','Notifications')).toBe(t('messages.markRead'))
  expect(actionLabel('READ','Preferences')).toBe(t('common.view'))
  expect(actionLabel('SCHEDULE','Operations')).toBe(t('operations.schedule.edit'))
  expect(actionLabel('SCHEDULE','Notices')).toBe(t('notice.schedule'))
  expect(actionLabel('APPROVE','Notices')).toBe(t('notice.approve'))
  expect(actionLabel('APPROVE','OaTasks')).toBe(t('oa.approve'))
  expect(actionLabel('TRANSFER','Files')).toBe(t('files.transfer'))
  expect(actionLabel('TRANSFER','Rbac')).toBe(t('wave.transfer'))
  expect(actionLabel('TRANSFER','OaTasks')).toBe(t('oa.transfer'))
  expect(actionLabel('OPENTENANTDICTIONARYITEMUPDATE')).toBe(t('dictionary.editItem'))
  expect(actionLabel('OPENSYSTEMTENANTGRANTSHISTORY')).toBe(t('platform.grantHistory.title'))
})
it.each([
  ['zh-CN','代码生成表','表单定义','个人资料'],
  ['en-US','Code generation table','Form definition','Personal details'],
])('translates change entities independently of the audit resource in %s', async (language,table,form,profile) => {
  localeState.code = language
  const log = {
    action:'IMPORT', resource:'Devtools',
    changesJson:JSON.stringify([{entity:'GeneratorTable',id:'84',field:'isDeleted',after:false}]),
  }
  const detail = mount(LogDetail,{global,props:{log,base:'/audit',allowIp:false}})
  expect(detail.get('.audit-changes tbody td:first-child').text()).toBe(table)
  expect(detail.get('.audit-changes tbody tr').text()).not.toContain('84')
  expect(detail.text()).not.toContain('GeneratorTable')
  await detail.setProps({log:{
    action:'UPDATE', resource:'FormSchemas',
    changesJson:JSON.stringify([{entity:'FormSchema',field:'name',entityLabel:'QA'}]),
  }})
  expect(detail.get('.log-resource').text()).toBe(form)
  expect(detail.get('.audit-changes tbody td:first-child').text()).toBe(form+' QA')
  await detail.setProps({log:{action:'UPDATE',resource:'Profiles'}})
  expect(detail.get('.log-resource').text()).toBe(profile)
  expect(changeLabel('FormSchemas',true)).toBe(form)
  expect(changeLabel('Profiles',true)).toBe(profile)
  expect(changeLabel('Profiles')).toBe('Profiles')
})
it('keeps eight audit changes and the pager in separate rows below a scrollable summary on a phone', async () => {
  vi.stubGlobal('innerWidth',390)
  vi.stubGlobal('innerHeight',844)
  const changesJson=JSON.stringify(Array.from({length:8},(_,i)=>({entity:'FormSchema',field:'name',after:String(i)})))
  const log={changesJson,detail:'long log message '.repeat(120)}
  const style=document.createElement('style')
  style.textContent=recordsCss
  document.head.append(style)
  const view=mount(LogDetail,{attachTo:document.body,props:{log,base:'/audit',allowIp:false},global:{plugins:[getActivePinia()!],stubs:{
    PageDialog:{template:'<div class="page-dialog"><div class="t-dialog__body"><slot/></div></div>'},
  }}})
  try {
    const summary=view.get('.audit-summary').element
    const changes=view.get('.audit-changes').element
    const pager=view.get('.pager').element
    expect(changes.querySelectorAll('tbody tr')).toHaveLength(8)
    expect(changes.nextElementSibling).toBe(pager)
    // jsdom 的 CSS 视口与 window.innerHeight 可以不同，按同一 CSS 视口换算。
    const viewport=document.createElement('div')
    viewport.style.height='100dvh'
    view.element.append(viewport)
    const cssHeight=parseFloat(getComputedStyle(viewport).height)
    const maxSummary=parseFloat(getComputedStyle(summary).maxBlockSize)
    expect(maxSummary).toBeCloseTo(Math.min(cssHeight*.32,280))
    expect(maxSummary).toBeLessThan(window.innerHeight*.4)
    expect(getComputedStyle(summary).overflow).toBe('auto')
    expect(getComputedStyle(pager).position).toBe('static')
    expect(summary.getAttribute('tabindex')).toBe('0')
    await view.setProps({log:{detail:'No changes'}})
    expect(view.find('.pager').exists()).toBe(false)
    expect(view.find('.audit-summary').exists()).toBe(false)
  } finally { style.remove() }
})

const runtimeHealth = {
  '/health/live':{status:'Alive'},
  '/health/ready':{status:'Degraded',database:true,redis:false},
  '/ops/overview':{ machineName:'Node42',dotnetVersion:'.NET 10',uptimeSeconds:50,workingSetBytes:1024,
    managedMemoryBytes:1024, databaseHealthy:true,cacheMode:'Redis',cacheHealthy:true,redisLatencyMs:3.75 },
}

it('correlates both log sources by trace and displays actual health readings',async () => {
  api.mockResolvedValueOnce(page({id,traceId:'trace42',logType:'LOGIN'}))
    .mockResolvedValueOnce({ logs:[{id,detail:'Audit result'}],calls:[{id,endpoint:'/catalog'}] })
    .mockImplementation(async path => ({
      '/ops/instances/node-b':{nodeId:'node-b',tasks:[{taskId:'8912345678901234',taskName:'Scheduled notices'}]},
      '/ops/instances':[{nodeId:'node-b',online:true,lastSeenAt:'2026-01-01T00:00:00Z',taskIds:[]}],
      '/ops/performance':{cpuCount:3,slowQueries:[{operation:'masked-sample'}]},
      ...runtimeHealth,
    } as Row)[path])
  const view = mount(EventLogPage,{global})
  await flushPromises()
  expect(view.text()).toContain('trace42')
  await click(view,'logs.correlate')
  expect(api).toHaveBeenLastCalledWith('/audit/correlations/trace42')
  expect(view.text()).toContain('Audit result')
  expect(view.text()).toContain('/catalog')
  const overview = mount(RuntimeOverview,{global})
  await flushPromises()
  for (const word of ['Node42','node-b','masked-sample',t('wave.live')+' · '+t('monitor.healthy'),
    t('wave.ready')+' · '+t('monitor.unhealthy'),t('monitor.database')+' · '+t('monitor.healthy')]) {
    expect(overview.text()).toContain(word)
  }
  expect(overview.text()).not.toMatch(/Alive|Degraded|\bDB\b/)
  expect(overview.text()).toContain('3.75 ms')
  await click(overview,'common.detail')
  expect(overview.text()).toContain('Scheduled notices')
  expect(overview.text()).not.toContain('8912345678901234')
})
it.each([null,135])('edits app limits (%s) and preserves the selected local expiry instant',async limit => {
  const app = { id,name:'Demo',status:1,allowedScopes:[],version:3,rateLimitPerMin:90,expireTime:'2026-10-03T23:15:00+00:00' }
  api.mockResolvedValueOnce(page(app)).mockResolvedValueOnce([]).mockResolvedValueOnce(app)
    .mockResolvedValueOnce(app).mockResolvedValueOnce(page(app))
  const view = mount(AppCatalog,{global})
  await flushPromises()
  await click(view,'common.edit')
  const rate = view.getComponent(TInputNumber)
  expect(rate.props('modelValue')).toBe(90)
  rate.vm.$emit('update:modelValue',limit)
  const picker = view.getComponent(TDatePicker)
  expect(picker.props('enableTimePicker')).toBe(true)
  expect(picker.props('modelValue')).toBe(app.expireTime)
  const local = new Date(2026,9,4,0,15,10)
  if (limit) picker.vm.$emit('update:modelValue',local)
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  if (limit === null) {
    expect(api.mock.calls.some(([,options])=>options?.method==='PUT')).toBe(false)
    return
  }
  expect(api).toHaveBeenCalledWith('/open-api/apps/'+id,{method:'PUT',body:expect.objectContaining({
    rateLimitPerMin:limit, version:3, expireTime:limit ? local.toISOString() : app.expireTime,
  })})
})
it('shows an app secret exactly once after create or rotation and never in the list',async () => {
  const app = {id,name:'Demo',appKey:'example',allowedScopes:[],hasSecret:true}
  api.mockResolvedValueOnce(page()).mockResolvedValueOnce([]).mockResolvedValueOnce({...app,appSecret:'sample-one'})
    .mockResolvedValueOnce(page(app)).mockResolvedValueOnce({...app,appSecret:'sample-two'}).mockResolvedValueOnce(page(app))
  const view = mount(AppCatalog,{global})
  await flushPromises()
  await click(view,'openapi.newApp')
  view.findAllComponents(AdaptiveSelect).find(s=>s.element.closest('.modal form'))!.vm.$emit('update:modelValue',1)
  view.getComponent(TInputNumber).vm.$emit('update:modelValue',115)
  await view.get('.modal form input').setValue('Demo')
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/open-api/apps',{method:'POST',body:expect.objectContaining({ rateLimitPerMin:115 })})
  expect(view.get('.modal code').text()).toBe('sample-one')
  await click(view,'common.done')
  expect(view.text()).not.toContain('sample-one')
  await click(view,'integrations.rotate')
  expect(api).not.toHaveBeenCalledWith('/open-api/apps/'+id+'/rotate-secret',expect.anything())
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  expect(api).not.toHaveBeenCalledWith('/open-api/apps/'+id+'/rotate-secret',expect.anything())
  view.getComponent(TInputNumber).vm.$emit('update:modelValue',0)
  await flushPromises()
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/open-api/apps/'+id+'/rotate-secret',{ method:'POST', query:{graceMinutes:0} })
  expect(view.get('.modal code').text()).toBe('sample-two')
  await click(view,'common.done')
  expect(view.text()).not.toContain('sample-two')
})
it('builds a .NET preview from the chosen table and dictionary settings',async () => {
  const table = { tableName:'example_test',tableComment:'Example',columns:[
    { columnName:'row_id',dataType:'int',isPrimaryKey:true,isNullable:false,columnComment:'' },
  ] }
  const columns = draftColumns(table,'Input','EQ')
  expect(columns[0]).toMatchObject({ propertyName:'RowId',inForm:false })
  expect(validConfig('RowId','example',columns)).toBe(false)
  api.mockResolvedValueOnce({enabled:true}).mockResolvedValueOnce(page()).mockResolvedValueOnce([table]).mockResolvedValueOnce({ files:[{path:'Demo.cs',language:'csharp',content:'class Demo {}'}] })
  const view = mount(DatabasePreviewPage,{global})
  await flushPromises()
  await click(view,'wave.quick')
  view.getComponent({name:'AdaptiveSelect'}).vm.$emit('change','example_test')
  await flushPromises()
  expect(view.text()).toContain('row_id')
  view.findAllComponents({name:'AdaptiveSelect'})[1].vm.$emit('update:modelValue','CRUD')
  await view.findAll('.toolbar label input').at(-1)!.setValue('example')
  await click(view,'devtools.codegen.preview')
  expect(api).toHaveBeenCalledWith('/devtools/codegen/preview',{method:'POST',body:{
    templateCategory:'CRUD',tableName:'example_test',entityName:'ExampleTest',moduleName:'example',columns,
  }})
  expect(view.get('pre').text()).toContain('class Demo')
})
it('loads a schema, blocks publish on dirty changes, saves the canvas and publishes a version',async () => {
  const row = { id, code:'conference_supply',name:'会务物资领用单',status:1,version:3,schemaJson:'[{"key":"orderNo","kind":"text","label":"Order No"}]' }
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce(row).mockResolvedValueOnce({...row,version:4})
    .mockResolvedValueOnce(page(row)).mockResolvedValueOnce({...row,publishedVersion:5}).mockResolvedValueOnce(page(row))
  const view = mount(FormBuilderPage,{global})
  await flushPromises()
  expect(api.mock.calls[0][0]).toBe('/form-schemas')
  view.getComponent({name:'AdaptiveSelect'}).vm.$emit('change',id)
  await flushPromises()
  const selector=view.getComponent(AdaptiveSelect)
  expect(selector.attributes('title')).toBe(row.name+' · '+row.code)
  expect(selector.get<HTMLInputElement>('input').element.value).toBe(row.name+' · '+row.code)
  expect(selector.classes()).toContain('schema-select')
  const width=schemaToolbar.match(/\.schema-select\s*\{[^}]*inline-size:\s*min\(100%,\s*(\d+)px\)/)
  // 复验样本实测文字 226px，选择框内边距与箭头共占 42px。
  expect(Number(width?.[1])).toBeGreaterThanOrEqual(226+42)
  expect(schemaToolbar).toMatch(/@media \(max-width: 900px\)[^}]*\.schema-select\s*\{[^}]*inline-size:\s*100%/)
  expect(view.get('.field strong').text()).toBe('Order No')
  await click(view,'devtools.formBuilder.text')
  expect(button(view,'common.publish').attributes('disabled')).toBeDefined()
  await click(view,'printing.draft')
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[2][0]).toBe('/form-schemas/'+id)
  expect(api.mock.calls[2][1]?.body.version).toBe(3)
  expect(JSON.parse(api.mock.calls[2][1]?.body.schemaJson)).toHaveLength(2)
  await click(view,'common.publish')
  expect(api).toHaveBeenCalledWith('/form-schemas/'+id+'/publish',{ method:'POST' })
  expect(view.text()).toContain(t('printing.publishedVersion',{version:5}))
})

it('allows task viewers to inspect history without management or protected trace access',async () => {
  const store = useSessionStore()
  store.current = {...store.current!, permissions:['ops.view']}
  const log = {id,triggerType:'MANUAL',nodeId:'node-01',status:'SUCCESS',durationMs:0,message:'Done',traceId:'trace52'}
  api.mockResolvedValueOnce(page({id,name:'Scan',status:1}))
    .mockResolvedValueOnce(page(log,{...log,id:'2',status:'FAILED'}, {...log,id:'3',triggerType:'SCHEDULED',status:'SKIPPED_LOCKED'}))
    .mockResolvedValueOnce({ logs:[{id,detail:'Trigger audit'}],calls:[] })
  const view = mount(OperationsPage,{global})
  await flushPromises()
  expect(view.findAll('button').map(actionName)).not.toContain(t('operations.schedule.run'))
  await click(view,'operations.history.title')
  expect(api).toHaveBeenLastCalledWith('/ops/tasks/'+id+'/logs',{signal:expect.any(AbortSignal),query:{page:1}})
  for (const value of ['node-01','0 ms','Done','trace52',t('monitor.skipped'),t('status.FAILURE'),t('monitor.manual')]) {
    expect(view.text()).toContain(value)
  }
  expect(view.findAll('button').some(b=>b.attributes('aria-label')===t('logs.correlate'))).toBe(false)
  store.current = {...store.current!,permissions:['ops.view','audit.view']}
  await flushPromises()
  await click(view,'logs.correlate')
  expect(api).toHaveBeenLastCalledWith('/audit/correlations/trace52')
  expect(view.text()).toContain('Trigger audit')
})

it('shows both actor types on an edited record', () => {
  const row = {createdByType:'OPEN_API',createdByName:'Integration',updatedByType:'SYSTEM',updatedByName:'Task'}
  const view = mount(ChangeRecord,{props:{row}})
  expect(view.text()).toContain('Integration · '+t('audit.actor.OPEN_API'))
  expect(view.text()).toContain('Task · '+t('audit.actor.SYSTEM'))
})

const rule: Rule = {businessType:'NOTICE_APPROVAL',enabled:true, inboxEnabled:true,emailEnabled:false,webhookEnabled:true,
  webhookUrl:'******',hasWebhookUrl:true,workdayStartHour:0,workdayEndHour:24,timeZoneId:'Asia/Shanghai',
  reminderEnabled:true,reminderIntervalMinutes:30,dailyReminderLimit:10,version:3}
it('validates channels, URL, hour ordering and numeric reminder limits', () => {
  const draft = {...ruleDraft(rule), inboxEnabled:false}
  const field = (key:string) => ruleFields(draft,false).find(f=>f.key===key)!
  expect(field('webhookUrl').required).toBe(true)
  expect(field('webhookUrl').validate!('******')).toBeTruthy()
  expect(field('webhookUrl').validate!('https://example.org/notify')).toBe('')
  draft.webhookEnabled = false
  expect(field('webhookEnabled').validate!(false)).toBeTruthy()
  draft.workdayStartHour = 24
  expect(field('workdayEndHour').validate!(24)).toBeTruthy()
  expect(field('dailyReminderLimit')).toMatchObject({min:1,max:10})
  expect(field('reminderIntervalMinutes')).toMatchObject({min:30,max:1440})
})
it('leaves unsaved rule fields blank and blocks incomplete submissions', async () => {
  const store = useSessionStore()
  store.current = {...store.current!,permissions:['settings.manage']}
  store.dicts = { yes_no:[{value:'1',label:'Yes'},{value:'2',label:'No'}] }
  api.mockResolvedValueOnce([{businessType:rule.businessType,hasWebhookUrl:false,enabled:null,workdayStartHour:null}])
  const view = mount(NotificationRulesPage,{global})
  await flushPromises()
  expect(view.find('.row-status-switch').exists()).toBe(false)
  expect(view.text()).not.toMatch(/null:00|undefined:00/)
  await click(view,'common.edit')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(view.findAll('.t-form__controls > .t-input__extra')).toHaveLength(10)
  expect(api).toHaveBeenCalledTimes(1)
  view.unmount()
})
it('saves a disabled webhook without a login field or an implicit address change',async()=>{
  const store = useSessionStore()
  store.current = {...store.current!,permissions:['settings.manage']}
  const saved = {...rule,webhookEnabled:false,hasWebhookUrl:false,webhookUrl:undefined}
  api.mockResolvedValueOnce([saved]).mockResolvedValueOnce(saved).mockResolvedValueOnce([saved])
  const view = mount(NotificationRulesPage,{global})
  await flushPromises()
  await click(view,'common.edit')
  expect(view.find('input[type=password]').exists()).toBe(false)
  expect(view.get('input[type=url]').attributes('autocomplete')).toBe('off')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[1][1]?.method).toBe('PUT')
  expect(api.mock.calls[1][1]?.body.webhookUrl).toBeUndefined()
})
it('clears a configured webhook only after explicit selection with the channel disabled', async () => {
  const store = useSessionStore()
  store.current = {...store.current!,permissions:['settings.manage']}
  store.dicts = { yes_no:[{value:'1',label:'Yes'},{value:'2',label:'No'}] }
  api.mockResolvedValueOnce([{...rule,webhookEnabled:false}]).mockResolvedValueOnce({}).mockResolvedValueOnce([])
  const view = mount(NotificationRulesPage,{global})
  await flushPromises()
  await click(view,'common.edit')
  await view.get('form input[type=checkbox]').setValue(true)
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[1][1]?.body).toMatchObject({webhookEnabled:false,webhookUrl:null})
  expect(api.mock.calls[1][1]?.body).not.toHaveProperty('clearSavedUrl')
  view.unmount()
})
it('renders the five effective notification rules and resets the open company rule with its new version', async () => {
  const store = useSessionStore()
  store.current = { ...store.current!, tenantId:'19', isSuperAdmin:false, tenant:{ ...store.tenant!,id:'19' },
    permissions:['settings.view','settings.manage'] }
  store.dicts.yes_no = [{value:'1',label:'Yes'},{value:'2',label:'No'}]
  const rules = ['NOTICE_APPROVAL','NOTICE_PUBLISH','NOTICE_RECEIPT','TENANT_EXPIRY','SYSTEM_ALERT']
    .map((businessType,i) => ({...rule,businessType,isOverridden:i===0,canReset:i===0}))
  const base = { ...rules[0], version:9, webhookUrl:null, webhookEnabled:false, hasWebhookUrl:false,
    isOverridden:false, canReset:false, timeZoneId:'UTC' }
  api.mockImplementation(async (url, options) => {
    if (url === '/notification-rules') return [...rules]
    if (url.endsWith('/reset')) return rules[0] = base
    if (options?.method === 'PUT') return {...base,version:10}
    throw new Error('Unexpected request ' + url)
  })
  const view = mount(NotificationRulesPage,{global})
  await flushPromises()
  expect(view.findAll('tbody tr')).toHaveLength(5)
  expect(view.get('tbody tr').text()).toContain(t('settings.isOverridden'))
  await click(view,'common.edit')
  await click(view,'workspace.reset')
  expect(api).toHaveBeenCalledWith('/notification-rules/NOTICE_APPROVAL/reset',{method:'POST'})
  expect(api.mock.calls.filter(([url]) => url === '/notification-rules')).toHaveLength(2)
  expect(view.getComponent(DynamicFormDialog).props('modelValue')).toMatchObject({ version:9, timeZoneId:'UTC', webhookUrl:'' })
  expect(view.get('tbody tr').text()).toContain(t('space.sysFlag'))
  expect(view.findAll('button').find(el => actionName(el) === t('workspace.reset'))?.attributes('disabled')).toBeDefined()
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/notification-rules/NOTICE_APPROVAL', {method:'PUT',body:expect.objectContaining({
    version:9, timeZoneId:'UTC', webhookEnabled:false, webhookUrl:undefined,
  })})
})

it('toggles only the rule enablement while preserving channels, work hours and webhook credentials',async () => {
  const store = useSessionStore()
  store.current = {...store.current!,permissions:['settings.manage']}
  api.mockResolvedValue([rule])
  const view = mount(NotificationRulesPage,{global})
  await flushPromises()
  await view.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/notification-rules/'+rule.businessType,{method:'PUT',body:{
    ...ruleDraft(rule),enabled:false,webhookUrl:undefined,
  }})
})
it('edits a saved rule without echoing a masked URL, reads it back and tests each channel',async () => {
  const store = useSessionStore()
  store.current = {...store.current!, permissions:['settings.view']}
  const meta = adminRoutes.find(r=>r.path==='notification-rules')!.meta!
  expect(meta.anyPermission).toEqual(['settings.view','settings.manage'])
  api.mockResolvedValueOnce([rule]).mockResolvedValueOnce(rule).mockResolvedValueOnce([rule])
    .mockResolvedValueOnce({businessType:rule.businessType,results:[
      {channel:'INBOX', status:'SENT',message:'delivered'},
      {channel:'WEBHOOK',status:'ATTENTION',message:'Check channel'}]})
  const view = mount(NotificationRulesPage,{global})
  await flushPromises()
  expect(view.text()).toContain('00:00 – 24:00')
  expect(view.findAll('button').map(actionName)).not.toContain(t('notificationRules.test'))
  expect(view.findAll('button').some(b => actionName(b) === t('common.edit'))).toBe(false)
  store.current = {...store.current!,permissions:['settings.view','settings.manage']}
  await flushPromises()
  await click(view,'common.edit')
  expect(view.find('input[type="password"]').exists()).toBe(false)
  expect((view.get('input[type="url"]').element as HTMLInputElement).value).toBe('')
  expect(view.get('input[type="url"]').attributes('autocomplete')).toBe('off')
  expect(view.get('form input[type=checkbox]').attributes('disabled')).toBeDefined()
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[1][0]).toBe('/notification-rules/NOTICE_APPROVAL')
  expect(api.mock.calls[1][1]?.method).toBe('PUT')
  expect(JSON.parse(JSON.stringify(api.mock.calls[1][1]?.body))).toEqual({...ruleDraft(rule),webhookUrl:undefined})
  await click(view,'notificationRules.test')
  expect(api).toHaveBeenLastCalledWith('/notification-rules/NOTICE_APPROVAL/test',{method:'POST'})
  expect(view.text()).toContain('delivered')
  expect(view.text()).toContain('Check channel')
})

const budget = {maxSourceRows:700,maxExportRows:230,defaultPageSize:14,maxPageSize:38,maxDimensions:2,queryTimeoutMs:3500}
const library = {id:'17',name:'Library',sourceType:'files',filters:[...searchDataset.filters,{key:'state',label:'File state',options:[{value:'READY',label:'Ready'}]}],metrics:['count','storageBytes'],fields:[
  {key:'state',label:'File state'},{key:'department',label:'Department'},{key:'storageBytes',label:'Size',numeric:true},
]}
const plan = {groupBy:['department'],columns:['department','bytes'],filters:{state:'READY'},aggregates:[{function:'sum',field:'storageBytes',alias:'bytes'}]}
const report = {id,name:'Volume',code:'volume',status:1,datasetId:library.id,configJson:JSON.stringify(plan),version:4}
const table = {columns:[{key:'department',label:'Department'},{key:'bytes',label:'Bytes used',numeric:true}],
  rows:[{department:'Quality',bytes:0}],summary:{bytes:9876,sourceCount:451},total:56,page:1,pageSize:14}
it('matches grouped metrics, aliases, and grouping limits without SQL or field guessing',()=>{
  expect(validPlan(plan,library,budget)).toBe(true)
  expect(output({groupBy:['state']},library)).toEqual(['state','count'])
  expect(planOf('{"dimensions":["state"]}')).toBeUndefined()
  expect(output({metrics:['storageBytes']},library)).toEqual(['storageBytes'])
  expect(validPlan({groupBy:['state','department']},library,{maxDimensions:1})).toBe(false)
  expect(validPlan({groupBy:['unknown']},library,budget)).toBe(false)
  expect(validPlan({columns:['missing']},library)).toBe(false)
  expect(validPlan({aggregates:[{function:'avg',field:'department'}]},library)).toBe(false)
  expect(validPlan({aggregates:[{function:'sum',field:'storageBytes',alias:'invalid name'}]},library)).toBe(false)
  expect(validPlan({aggregates:[...plan.aggregates,...plan.aggregates]},library)).toBe(false)
  expect(planOf('{"aggregates":[null]}')).toBeUndefined()
  expect(planOf('not-json')).toBeUndefined()
  expect(planOf('{"sort":{"key":"state","direction":1}}')).toBeUndefined()
})
it('keeps private filter values out of DOM fields and prunes all stale choices on dataset change',async()=>{
  const org = {key:'orgId',label:'Organization ID'}
  const files = {...library,fields:[{key:'id',label:'ID'},org,...library.fields],filters:[org,...library.filters]}
  const notices = {id:'18',name:'Bulletins',fields:[org,{key:'title',label:'Title'}],metrics:['count'],
    filters:[org,{key:'status',label:'Status',options:[{value:'PUBLISHED',label:'Published'}]}]}
  const row = {...report,configJson:JSON.stringify({...plan,groupBy:['state'],metrics:['storageBytes'],
    columns:['state','storageBytes','bytes'],sort:{key:'bytes',direction:'DESC'},filters:{orgId:id,state:'READY'}})}
  api.mockImplementation(async url => url==='/reports/options' ? {datasets:[files,notices],orgs:[{id,name:'Our team'}]}
    : url==='/reports/limits' ? budget : url==='/reports' ? page(row) : row)
  const view=mount(DefinitionPage,{global,props:{resource:'reports'}})
  await flushPromises()
  await click(view,'common.edit')
  const modal=view.get('.modal')
  expect(modal.find('textarea').exists()).toBe(false)
  expect(modal.text()).toContain(t('reports.countHint'))
  expect(modal.text()).not.toContain(t('wave.planHint'))
  const groups = view.findAllComponents(AdaptiveSelect).find(s=>s.props('multiple'))!
  expect(selectOptions(groups).map(o=>o.label)).toContain(t('common.organization'))
  expect(selectOptions(groups).map(o=>o.value)).not.toContain('id')
  const values=()=>modal.findAll<HTMLInputElement>('input').map(input=>input.element.value).join(' ')
  expect(values()).not.toMatch(/READY|PUBLISHED|\d{15,}/)
  const binding=view.findAllComponents(AdaptiveSelect).find(s=>s.props('modelValue')===files.id)!
  binding.vm.$emit('update:modelValue',notices.id)
  await flushPromises()
  const designer=view.getComponent(ReportDesigner)
  expect(designer.props('modelValue')).toEqual({filters:{orgId:id}})
  const status=designer.findAllComponents(AdaptiveSelect).find(s=>s.props('ariaLabel')==='Status')!
  status.vm.$emit('update:modelValue','PUBLISHED')
  await flushPromises()
  expect(designer.get('summary').text()).toContain('2')
  expect(values()).not.toMatch(/READY|PUBLISHED|\d{15,}/)
  await modal.get('form').trigger('submit')
  await flushPromises()
  expect(JSON.parse(api.mock.calls.find(([,o])=>o?.method==='PUT')![1]!.body.configJson))
    .toEqual({filters:{orgId:id,status:'PUBLISHED'}})
})
it('requires an explicit visual plan and dataset columns instead of blank JSON defaults',async()=>{
  expect(validPlan({},library)).toBe(false)
  expect(planOf()).toBeUndefined()
  const row={id,code:'data',name:'Dataset',status:1,sourceType:'files',columnsJson:'[]'}
  const sources=[{value:'files',label:'Files',fields:[{key:'id',label:'ID'},...library.fields]}]
  api.mockImplementation(async url => url.endsWith('/source-options') ? sources : url.endsWith('/'+id) ? row : page(row))
  const view=mount(DefinitionPage,{global,props:{resource:'report-datasets'}})
  await flushPromises()
  await click(view,'common.edit')
  const modal=view.get('.modal')
  expect(modal.find('textarea').exists()).toBe(false)
  await modal.get('form').trigger('submit')
  await flushPromises()
  expect(modal.get('.t-input__extra').text()).toContain(t('table.columns'))
  expect(api.mock.calls.some(([,o])=>o?.method==='PUT')).toBe(false)
  const columns=view.findAllComponents(AdaptiveSelect).find(s=>s.props('multiple'))!
  expect(selectOptions(columns).map(o=>o.value)).toEqual(['state','department','storageBytes'])
  columns.vm.$emit('update:modelValue',['department'])
  await flushPromises()
  await modal.get('form').trigger('submit')
  await flushPromises()
  const body=api.mock.calls.find(([,o])=>o?.method==='PUT')![1]!.body
  expect(body.columnsJson).toBe('["department"]')
  expect(body).not.toHaveProperty('columns')
})
it('saves a visual report plan with group, metric, filters and server-supplied columns',async()=>{
  api.mockImplementation(async url=>{
    if(url==='/reports/options') return {datasets:[library],orgs:[]}
    if(url==='/reports/limits') return budget
    if(url==='/reports') return page(report)
    return report
  })
  const view=mount(DefinitionPage,{global,props:{resource:'reports'}})
  await flushPromises()
  expect(view.get('.page-heading p').text()).toContain('3500')
  expect(view.get('.page-heading h1').element.compareDocumentPosition(view.get('.page-heading p').element) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  await click(view,'common.edit')
  const selects=view.findAllComponents(AdaptiveSelect).filter(s=>s.props('multiple'))
  selects[0].vm.$emit('update:modelValue',['state'])
  await flushPromises()
  selects[1].vm.$emit('update:modelValue',['count'])
  await flushPromises()
  selects[2].vm.$emit('update:modelValue',['state','count','bytes'])
  await flushPromises()
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  const write=api.mock.calls.find(([,o])=>o?.method==='PUT')
  expect(write?.[0]).toBe('/reports/'+id)
  expect(write?.[1]?.body).toMatchObject({datasetId:library.id,version:4})
  expect(JSON.parse(write?.[1]?.body.configJson)).toMatchObject({...plan,groupBy:['state'],metrics:['count'],columns:['state','count','bytes']})
})
it('renders dynamic keys and exports the exact submitted filters including cleared defaults',async()=>{
  api.mockResolvedValueOnce(table).mockResolvedValueOnce(table).mockResolvedValueOnce(new Blob(['test']))
  const view=mount(ReportResults,{global,props:{report,orgs:[],dataset:library,limits:budget}})
  await flushPromises()
  for(const value of ['Quality','Bytes used','9876','451']) expect(view.text()).toContain(value)
  expect(view.getComponent(ListPagination).props('pagination')).toMatchObject({maxSize:38,defaultSize:14})
  expect(api.mock.calls[0][1]?.body).toEqual({page:1,filters:{state:'READY'}})
  view.getComponent(AdaptiveSelect).vm.$emit('update:modelValue',undefined)
  await flushPromises()
  expect(button(view,'common.export').attributes('disabled')).toBeDefined()
  await view.get('form').trigger('submit')
  await flushPromises()
  await chooseFormat(view,t('sheets.excel'))
  expect(api.mock.calls[2][1]?.body).toEqual({filters:{state:''},format:'xlsx'})
})
it('loads catalog sources by name and keeps built-in codes out of the editor',async()=>{
  const row = {id,code:'org_staff_summary',name:'Staffing',builtIn:true,status:1,sourceType:'org_staff_summary',columnsJson:'[]'}
  const choices = [{value:'org_staff_summary',label:'Staff totals'},{value:'custom_source',label:'Partner totals'}]
  api.mockImplementation(async url=>url.endsWith('/source-options') ? choices : url.endsWith('/'+id) ? row : page(row))
  const view=mount(DefinitionPage,{global,props:{resource:'report-datasets'}})
  await flushPromises()
  expect(view.text()).toContain('Staff totals')
  expect(view.text()).not.toContain(row.code)
  await click(view,'common.edit')
  expect(view.get('.modal').text()).toContain('Staff totals')
  expect(view.get('.modal').html()).not.toContain(row.code)
  await click(view,'common.cancel')
  await click(view,'common.add')
  const labels=view.findAllComponents(AdaptiveSelect).flatMap(select=>selectOptions(select).map(item => item.label))
  expect(labels).toEqual(expect.arrayContaining(['Staff totals','Partner totals']))
  expect(labels.join(' ')).not.toContain('custom_source')
})
it('distinguishes legacy public datasets from explicit empty grants and unavailable sources',async()=>{
  api.mockResolvedValueOnce(page(
    {id:'1',code:'org_staff_summary',builtIn:true,grantConfigured:false,grantedTenantIds:[]},
    {id:'2',code:'files',builtIn:true,grantConfigured:false,grantedTenantIds:[]},
    {id:'3',code:'org_staff_summary',builtIn:true,grantConfigured:true,grantedTenantIds:[]})).mockResolvedValueOnce([])
  const catalog=mount(DefinitionPage,{global,props:{resource:'report-datasets'}})
  await flushPromises()
  expect(catalog.text().split(t('insights.public'))).toHaveLength(3)
  expect(catalog.text().split(t('reports.notGranted'))).toHaveLength(2)
  api.mockImplementation(async url=>url==='/reports/options'?{datasets:[]}:url==='/reports/limits'?budget:page())
  const view=mount(DefinitionPage,{global,props:{resource:'reports'}})
  await flushPromises()
  expect(view.text()).toContain(t('wave.noAccess'))
})

const template = {id,name:'Label',code:'label',version:2,lifecycle:'PUBLISHED',paperSize:'A4',orientation:'PORTRAIT',
  layoutJson:printDoc,binding:{type:'report',reportId:id},status:1,publishedVersion:3}
const canvasLimits = {maxWidth:1200,maxHeight:1300,maxElements:1,maxTextLength:70,systemVariables:['actor.name']}
it('retains a report binding when saving visual field edits and respects the element budget',async()=>{
  api.mockImplementation(async url=>{
    if(url==='/print-templates') return page(template)
    if(url.endsWith('/limits')) return canvasLimits
    if(url.endsWith('/bindings')) return [{...template.binding,name:'Volume',fields:table.columns}]
    return template
  })
  const view=mount(DefinitionPage,{global,props:{resource:'print-templates'}})
  await flushPromises()
  await click(view,'common.edit')
  expect(view.getComponent({name:'HiprintFrame'}).props('limits')).toEqual(canvasLimits)
  expect(view.getComponent({name:'HiprintFrame'}).props('source').fields).toEqual(table.columns)
  const name = view.get('.modal form input[aria-label="'+t('common.name')+'"]')
  await name.setValue('  ')
  await view.get('.modal form').trigger('submit')
  expect(view.text()).toContain(t('form.required',{label:t('common.name')}))
  await name.setValue('Label')
  expect(view.text()).not.toContain(t('form.required',{label:t('common.name')}))
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  const body=api.mock.calls.find(([,o])=>o?.method==='PUT')?.[1]?.body
  expect(body.binding).toEqual(template.binding)
  expect(body.layoutJson).toBe(printDoc)
})
it('uses the published object binding even if a later draft changed it, and prints only the isolated hiprint frame',async()=>{
  const version = {id:'51',versionNo:3,binding:{type:'user'}}
  printNow.mockClear()
  api.mockResolvedValueOnce(page(version)).mockResolvedValueOnce(page({value:'987654321012345678',label:'Avery'})).mockResolvedValueOnce({templateId:id,versionId:'51',layoutJson:printDoc,printData:{name:'Avery'}})
  const view=mount(BusinessPrint,{global,props:{row:template}})
  await flushPromises()
  await click(view,'form.pick')
  expect(api.mock.calls[1][0]).toBe('/print-templates/'+id+'/record-options')
  expect(api.mock.calls[1][1]?.query).toMatchObject({versionId:'51',page:1})
  expect(view.text()).not.toContain('987654321012345678')
  await click(view,'form.confirm')
  await click(view,'wave.render')
  expect(api.mock.calls[2]).toEqual(['/print-templates/'+id+'/render',{method:'POST',body:{recordId:'987654321012345678',versionId:'51'}}])
  expect(view.getComponent({name:'HiprintFrame'}).props('printData')).toEqual({name:'Avery'})
  await click(view,'printing.print')
  expect(printNow).toHaveBeenCalledOnce()
  await click(view,'appearance.clear')
  expect(view.find('.hip-stub').exists()).toBe(false)
})
it('renders a selected historical report snapshot with its own paging and authorized filters',async()=>{
  const version={id:'50',versionNo:2,binding:template.binding}
  api.mockResolvedValueOnce(report).mockResolvedValueOnce({datasets:[library]}).mockResolvedValueOnce(budget)
    .mockResolvedValueOnce({versionId:'50',templateId:id,layoutJson:printDoc,printData:{rows:table.rows},total:56})
  const view=mount(BusinessPrint,{global,props:{row:template,version}})
  await flushPromises()
  await view.get('.criteria input').setValue(' Test ')
  await click(view,'wave.render')
  expect(api.mock.calls[3][1]?.body).toEqual({versionId:'50',query:{page:1,pageSize:14,filters:{keyword:'Test',state:'READY'}}})
  expect(view.text()).toContain(t('wave.printCount',{rows:1,total:56}))
})
it('retires templates after confirmation, preserving history and sample access only',async()=>{
  const retired = {...template,lifecycle:'RETIRED'}
  api.mockResolvedValueOnce(page(template)).mockResolvedValueOnce(canvasLimits).mockResolvedValueOnce(retired).mockResolvedValueOnce(page(retired))
  const view=mount(DefinitionPage,{global,props:{resource:'print-templates'}})
  await flushPromises()
  await click(view,'wave.retire')
  expect(dialogs.confirmAction).toHaveBeenCalled()
  expect(api.mock.calls[2]).toEqual(['/print-templates/'+id+'/retire',{method:'POST'}])
  expect(view.text()).toContain(t('wave.RETIRED'))
  for(const key of ['wave.retire','wave.businessPrint','common.edit','common.publish','common.delete']) {
    expect(view.findAll('button').some(b=>actionName(b)===t(key))).toBe(false)
  }
  expect(button(view,'common.preview')).toBeTruthy()
  expect(button(view,'insights.history')).toBeTruthy()
  const old=mount(BusinessPrint,{global,props:{row:retired,version:{id:'50'}}})
  await flushPromises()
  expect(old.find('iframe').exists()).toBe(false)
  expect(api).toHaveBeenCalledTimes(4)
})

it('uses the shared audit endpoint for tenant sessions, masks by default and confirms one reveal per detail', async () => {
  const store = useSessionStore()
  const meta = adminRoutes.find(r => r.path === 'audit-logs')!.meta!
  expect(canOpenRoute(meta,store.allowed)).toBe(true)
  store.current = {...store.current!,tenantId:id,isSuperAdmin:false,tenant:{...store.tenant!,id},permissions:['audit.view']}
  expect(canOpenRoute(meta,store.allowed)).toBe(true)
  const entry = {id,logType:'OPERATION',ip:'***',source:'ARCHIVE',traceId:'tid',
    changesJson:JSON.stringify([
      {entity:'Position',entityLabel:'产品经理',field:'status',before:2,after:'1'},
      {entity:'Organization',field:'isDeleted',before:true,after:false},
      {entity:'Contact',field:'name',before:'old',after:'updated',extra:'ignore'},{entity:'User',id:'19',entityLabel:'Walker',field:'orgId',beforeLabel:'Marketing',afterLabel:'Research'}])}
  api.mockImplementation(async path => {
    if (path.endsWith('/ip')) return {ip:'192.0.2.1'}
    if (path.endsWith('/tid')) return {logs:[{id,logType:'OPERATION',detail:'joined'}],tasks:[]}
    if (path.endsWith('/logs')) return page(entry)
    return entry
  })
  const view = mount(EventLogPage,{global,props:{}})
  await flushPromises()
  await click(view,'common.detail')
  expect(view.text()).toContain('updated')
  expect(view.text()).not.toContain('ignore')
  for(const label of [t('space.posName'),'产品经理',t('common.disable'),t('common.enable'),t('audit.deletedField'),
    t('common.yes'),t('common.no'),t('audit.userEntity'),t('accounts.department'),'Walker','Marketing','Research']) expect(view.text()).toContain(label)
  expect(view.text()).not.toContain(t('audit.revealIp'))
  expect(view.text()).toContain(t('audit.archiveSettings'))
  expect(changes('invalid')).toEqual([])
  store.current = {...store.current!,permissions:['audit.view','audit.ip']}
  await flushPromises()
  await click(view,'audit.revealIp')
  expect(view.text()).toContain('192.0.2.1')
  expect(view.text()).not.toContain(t('audit.revealIp'))
  expect(api).toHaveBeenCalledWith('/audit/logs/'+id+'/ip',{method:'POST'})
  expect(dialogs.confirmAction).toHaveBeenCalledOnce()
  await click(view,'logs.correlate')
  expect(view.text()).toContain('joined')
  expect(api.mock.calls.every(([url])=>url.startsWith('/audit/'))).toBe(true)
})
it('retains submitted historical audit filters on confirmed full IP export', async () => {
  const store = useSessionStore()
  store.current = {...store.current!,permissions:['audit.view','audit.ip']}
  api.mockResolvedValue(page())
  const view = mount(EventLogPage,{global})
  await flushPromises()
  const selects = view.findAllComponents(AdaptiveSelect)
  selects.find(s => s.props('placeholder') === t('audit.source'))!.vm.$emit('update:modelValue','ARCHIVE')
  selects.find(s => s.props('placeholder') === t('wave.outcome'))!.vm.$emit('update:modelValue',false)
  await view.get('form').trigger('submit')
  await flushPromises()
  await view.get('input[type=checkbox]').setValue(true)
  await chooseFormat(view,t('sheets.excel'))
  expect(api).toHaveBeenLastCalledWith('/audit/logs/export',{method:'POST',blob:true,body:{source:'ARCHIVE',success:false,format:'xlsx',fullIp:true}})
  expect(dialogs.confirmAction).toHaveBeenCalledOnce()
})
it('limits numeric cron to the six server ranges and sends only one scheduling method', () => {
  expect(validCron('0 */15 7-20 ? 1,3 1-5')).toBe(true)
  expect(validCron('0 0 0 31 2 *')).toBe(false)
  expect(describeCron('0 0 0 31 2 *')).toBe('')
  const language = localeState.code
  try {
    localeState.code='zh-CN'
    expect(describeCron('0 */15 * * * *')).toContain('15 分钟')
    localeState.code='en-US'
    expect(describeCron('0 */15 * * * *')).toContain('15 minutes')
  } finally { localeState.code=language }
  for (const bad of ['0 0 0 * *','60 0 0 * * *','0 0 0 0 * *','0 0 0 * * MON','0 0 0 L * ?','0 0 0 * * */0']) expect(validCron(bad)).toBe(false)
  const task = {version:3,intervalMs:1200,cronExpression:'0 0 * * * *',misfirePolicy:'SKIP',remark:'weekly'}
  expect(scheduleInput({...task,scheduleMode:'INTERVAL'})).not.toHaveProperty('cronExpression')
  expect(scheduleInput({...task,scheduleMode:'CRON'})).not.toHaveProperty('intervalMs')
  expect(canRun({status:2,canTrigger:true})).toBe(true)
  expect(canRun({status:3,canTrigger:true})).toBe(false)
  expect(canRun({status:1,canTrigger:false})).toBe(false)
})
it('renders disabled tasks, saves a versioned interval and keeps replay separate from retry', async () => {
  const task = {id,status:3,name:'Replay',code:'log_replay',version:6,canTrigger:false,scheduleMode:'INTERVAL',intervalMs:2000,misfirePolicy:'SKIP'}
  const log = {id:'9',nodeId:'worker',taskCode:task.code,status:'FAILED'}
  const path = '/ops/tasks/'+id
  for (const patch of [{taskCode:'other'},{status:'SUCCESS'},{retryOfId:'4'},{retriedById:'6'}]) expect(retryCandidate({...log,...patch})).toBe(false)
  api.mockImplementation(async url => {
    if (url.endsWith('/tasks')) return page(task)
    if (url.endsWith('/logs')) return page(log)
    if (url.endsWith('/replay')) return [{detail:'timeline sample'}]
    return log
  })
  const view = mount(OperationsPage,{global})
  await flushPromises()
  expect(button(view,'operations.schedule.run').attributes('disabled')).toBeDefined()
  await click(view,'operations.schedule.edit')
  await view.get('form.form-grid').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith(path+'/schedule',{method:'PUT',body:{version:6,intervalMs:2000,misfirePolicy:'SKIP'}})
  await click(view,'operations.history.title')
  await click(view,'common.detail')
  expect(view.text()).toContain('timeline sample')
  expect(button(view,'wave.retry').attributes('disabled')).toBeDefined()
  expect(api.mock.calls.some(([p]) => p.endsWith('/retry'))).toBe(false)
})
it.each([
  ['zh-CN','notice_publish','公告预约发布扫描','SCHEDULED','operations.triggerScheduled'],
  ['en-US','tenant_expiry','Tenant expiry scan','MANUAL','monitor.manual'],
])('localizes the related execution timeline in %s without relabeling unrelated events',async (language,code,name,action,trigger) => {
  localeState.code = language
  const log = { id:'6', taskCode:code, triggerType:action, status:'SUCCESS' }
  api.mockImplementation(async url => {
    if (url.endsWith('/tasks')) return page({id,code,name,status:1})
    if (url.endsWith('/logs')) return page(log)
    if (url.endsWith('/replay')) return [
      {id:'1',action,resource:code,detail:'SUCCESS',level:'INFO'},
      {id:'2',action,resource:code,detail:'FAILED',level:'ERROR'},
      {id:'3',action:'other',resource:'worker',detail:'timeline sample'},
    ]
    return log
  })
  const view=mount(OperationsPage,{global})
  await flushPromises()
  await click(view,'operations.history.title')
  const filters = view.findAll('.modal form.toolbar .t-select input')
  expect(filters.map(field=>field.attributes('aria-label'))).toEqual(['audit.source','wave.trigger','wave.outcome'].map(key=>t(key)))
  await click(view,'common.detail')
  const timeline = view.get('.replay-events').findAll('tbody tr').map(row=>row.findAll('td').slice(3).map(cell=>cell.text()))
  expect(timeline).toEqual([
    [t(trigger),name,t('status.SUCCESS')],
    [t(trigger),name,t('status.FAILURE')],
    ['—','—','timeline sample'],
  ])
})
it.each([
  {language:'zh-CN', source:'LIVE', tenantName:'星河科技'},
  {language:'en-US', source:'ARCHIVE', tenantName:'Northwind'},
  {language:'zh-CN', source:'ARCHIVE', tenantName:null},
  {language:'en-US', source:'LIVE', tenantName:'   '},
])('uses the execution tenant from the detail response in $language ($source)',async ({language,source,tenantName}) => {
  localeState.code = language
  const tenantId = '885239092219971'
  const log = {id:'885239092219972',source,taskCode:'notice_publish',triggerType:'SCHEDULED',status:'SUCCESS',tenantId}
  api.mockImplementation(async path => {
    if (path.endsWith('/tasks')) return page({id,name:'Notices',status:1})
    if (path.endsWith('/logs')) return page(log)
    if (path.endsWith('/replay')) return [{tenantName:'Another tenant',level:'INFO'}]
    return {...log,tenantName}
  })
  const view = mount(OperationsPage,{global})
  await flushPromises()
  await click(view,'operations.history.title')
  await click(view,'common.detail')
  const detail = view.findAll('.modal').at(-1)!.get('.run-detail')
  expect(detail.findAll('p').map(p=>p.text())).toContain(t('space.tenant')+' · '+(tenantName?.trim()||'—'))
  expect(detail.text()).not.toContain(tenantId)
  expect(detail.text()).not.toContain('Another tenant')
})
it('routes an eligible one-time retry through the original execution and reloads history',async () => {
  const root = '/ops/tasks/'+id+'/logs'
  const log = {id:'885239092219976',nodeId:'worker',taskCode:'log_replay',triggerType:'SCHEDULED',status:'FAILED'}
  api.mockImplementation(async url => {
    if (url.endsWith('/tasks')) return page({id,status:2,name:'Replay',canTrigger:true})
    if (url.endsWith('/logs')) return page(log)
    if (url.endsWith('/replay')) return []
    if (url.endsWith('/retry')) return {lastStatus:'SUCCESS'}
    return log
  })
  const view = mount(OperationsPage,{global})
  await flushPromises()
  await click(view,'operations.history.title')
  await click(view,'common.detail')
  const detail=view.findAll('.modal').at(-1)!.text()
  expect(detail).toContain('Replay')
  expect(detail).toContain(t('operations.triggerScheduled'))
  expect(detail).not.toContain(log.id)
  expect(detail).not.toMatch(/log_replay|SCHEDULED/)
  const retry = view.get('.run-detail .t-button')
  expect(retry.text()).toBe(t('wave.retry'))
  expect(retry.find('svg').exists()).toBe(true)
  await click(view,'wave.retry')
  expect(api).toHaveBeenCalledWith(root+'/'+log.id+'/retry',{method:'POST'})
  expect(api.mock.calls.filter(([url]) => url === root)).toHaveLength(2)
})
it.each(['zh-CN','en-US'])('labels the cache key group and type in the list and detail in %s',async language=>{
  localeState.code = language
  const key = {id:'test',name:'key-1',type:'LOCAL'}
  api.mockResolvedValueOnce(page(key)).mockResolvedValueOnce({key,maskedValue:'masked'})
  const view = mount(CacheKeys,{global,props:{group:'language'}})
  await flushPromises()
  expect(view.get('.modal').attributes('title')).toContain(t('monitor.language'))
  expect(view.get('tbody').text()).toContain(t('operations.cache.local'))
  await click(view,'common.detail')
  expect(view.get('.modal .modal b').text()).toContain(t('operations.cache.local'))
  expect(view.text()).not.toContain('LOCAL')
  for (const type of ['STRING','LIST','SET','SORTEDSET','HASH','STREAM']) expect(cacheTypeLabel(type)).not.toBe(type)
  expect(cacheTypeLabel('extension')).toBe('extension')
})
it('refreshes the current cache category after a key expires',async () => {
  const info=vi.spyOn(MessagePlugin,'info')
  api.mockResolvedValueOnce(page({id:'abc',name:'expired'})).mockRejectedValueOnce(new ApiError(404,{})).mockResolvedValueOnce(page())
  const view=mount(CacheKeys,{global,props:{group:'language'}})
  await flushPromises()
  await click(view,'common.detail')
  expect(info).toHaveBeenCalledWith(t('operations.cache.expiredRefresh'))
  expect(api.mock.calls[2]).toMatchObject(['/ops/cache/keys',{query:{groupCode:'language',page:1}}])
  expect(view.findAll('.modal')).toHaveLength(1)
  expect(view.text()).not.toContain('expired')
})
it.each(['session','language'])('protects sessions and addresses cache keys only by opaque id (%s)',async group => {
  const key = {name:'masked***',id:'abc',clearable:true,ttlSeconds:'-1',sizeBytes:'128'}
  api.mockResolvedValueOnce(page(key)).mockResolvedValueOnce({key,maskedValue:'masked content'})
    .mockResolvedValueOnce({deletedCount:1}).mockResolvedValueOnce(page())
  const view = mount(CacheKeys,{props:{group},global})
  await flushPromises()
  expect(view.text()).toContain(t('common.permanent'))
  await click(view,'common.detail')
  expect(view.text()).toContain('masked content')
  expect(api).toHaveBeenCalledWith('/ops/cache/keys/abc')
  if (group === 'session') expect(view.findAll('button').some(b => actionName(b) === t('common.delete'))).toBe(false)
  else {
    await click(view,'common.delete')
    expect(api).toHaveBeenCalledWith('/ops/cache/keys/abc',{method:'DELETE'})
  }
})
it.each(['interfaces','schema'] as const)('filters the %s tree by real metadata, pinyin and original identifiers', async source => {
  const docs = source === 'interfaces'
  const metadata = docs ? [
    { group:'Event', items:[{path:'/events', method:'GET', summary:'查询操作日志'}] },
    { group:'People', items:[{path:'/members', method:'GET'}, {path:'/team', method:'GET', summary:'审核用户账号'}] },
  ] : [
    { tableName:'sys_event', entity:'Event', exists:true, columns:[{columnName:'notes', columnComment:'操作日志'}] },
    { tableName:'sys_people', entity:'People', exists:true, columns:[{columnName:'code'}, {columnName:'owner', columnComment:'所属用户账号'}] },
  ]
  api.mockResolvedValueOnce(metadata)
  const view = mount(docs ? InterfaceDocs : SchemaBrowser, {global, attachTo:document.body})
  await flushPromises()
  const visible = () => view.findAll('.facet-aside .t-tree__item:not(.t-tree__item--hidden) [data-id]')
    .map(item => item.attributes('data-id'))
  const people = docs ? 'People' : 'sys_people'
  const events = docs ? 'Event' : 'sys_event'
  const input = view.get('.facet-search input')
  expect(view.get('.facet-aside').text()).not.toContain('用户')
  for (const [term, name] of [['日志',events], ['rz',events], ['用户',people], ['YongHu',people], ['PEOPLE',people], ['zh',people], ['zhanghao',people], ['yh',people]]) {
    await input.setValue(term)
    await flushPromises()
    await vi.waitFor(() => expect(visible()).toEqual([name]))
  }
  await view.get('[data-id="' + people + '"]').trigger('click')
  await flushPromises()
  expect(view.getComponent(ListPagination).props()).toMatchObject({ page:1, total:2 })
  expect(view.get('.facet-content tbody').text()).toContain(docs ? '/team' : 'owner')
  expect(view.get('.facet-content tbody').text()).not.toContain('操作日志')
  await input.setValue('')
  await vi.waitFor(() => expect(visible()).toEqual([events,people]))
  expect(api).toHaveBeenCalledOnce()
})

it('shows entity differences and distinguishes inferred table associations',async () => {
  const columnComment = '数据库类型 · MySQL, SQL Server, PostgreSQL, Oracle, SQLite, MariaDB, OceanBase, Kingbase and other supported engines'
  api.mockResolvedValue([{tableName:'dept',exists:true,entity:'Department',columns:[{columnName:'org_id',columnComment,isPrimaryKey:true,isNullable:false},
      {columnName:'owner',isPrimaryKey:false,isNullable:true},{columnName:'external'}],
    relations:[{column:'org_id',relatedTable:'parentTable'}], missingColumns:['missing_one'],extraColumns:['extra_one']}])
  const view = mount(SchemaBrowser,{global,attachTo:document.body})
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/operations/schema/tables',expect.objectContaining({signal:expect.any(AbortSignal)}))
  const flags = () => view.findAll('.facet-content tbody tr').map(row=>
    row.findAll('.boolean-tag.t-tag--light-outline:not(.t-size-s)').map(tag=>[tag.text(),tag.classes().find(c=>/^t-tag--(warning|primary|default)$/.test(c))]))
  const no = [t('common.no'),'t-tag--default']
  const expected = [[[t('common.yes'),'t-tag--warning'],no],[no,[t('common.yes'),'t-tag--primary']],[]]
  expect(flags()).toEqual(expected)
  const comment = view.get('.facet-layout .facet-content tbody td:last-child')
  expect(tableColumn(view,'columnComment').ellipsis).toBe(false)
  expect(comment.find('.t-table__ellipsis').exists()).toBe(false)
  expect(comment.text()).toBe(columnComment)
  await setRecordWidth(view,358)
  expect(view.get('.facet-content tbody td:last-child').text()).toBe(columnComment)
  expect(flags()).toEqual(expected)
  await setRecordWidth(view,1346)
  expect(tableColumn(view,'columnComment').ellipsis).toBe(false)
  const metadata = view.get('.panel > header.panel-body')
  for (const term of ['missing_one','extra_one','parentTable','Department']) expect(metadata.text()).toContain(term)
})

it('fails closed on generator status without querying physical or imported tables',async () => {
  api.mockResolvedValue({enabled:false})
  const view = mount(DatabasePreviewPage,{global})
  await flushPromises()
  expect(api).toHaveBeenCalledExactlyOnceWith('/devtools/codegen/status',{signal:expect.any(AbortSignal),query:undefined})
  expect(view.get('h1').text()).toBe(t('devtools.codegen.title'))
  expect(view.text()).toContain(t('devtools.codegen.disabled'))
  expect(view.text()).not.toContain(t('devtools.codegen.import'))
})
it('uses stored templates for versioned sync, multiple preview files and ZIP download',async () => {
  const root = '/devtools/codegen/tables'
  const row = {id,tableName:'orders',version:4,config:{templateCategory:'SUB',entityName:'Order'}}
  const zip = new Blob(['sample'])
  api.mockImplementation(async path => {
    if (path.endsWith('/status')) return {enabled:true}
    if (path.endsWith('/preview')) return {files:[{path:'server/Order.cs',content:'Order'},{path:'web/Items.vue',content:'Items'}]}
    if (path.endsWith('/download')) return zip
    if (path.endsWith('/db-tables')) return [{tableName:'lines'}]
    return page(row)
  })
  const view = mount(DatabasePreviewPage,{global})
  await flushPromises()
  expect(view.text()).toContain('Master and detail')
  await click(view,'devtools.codegen.import')
  view.getComponent(AdaptiveSelect).vm.$emit('update:modelValue','lines')
  view.findAllComponents(AdaptiveSelect)[1].vm.$emit('update:modelValue','CRUD')
  await view.get('form.form-grid input[aria-label="'+t('schemas.module')+'"]').setValue('demo')
  await flushPromises()
  await view.get('form.form-grid').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith(root+'/import',{method:'POST',body:{tableName:'lines',moduleName:'demo',templateCategory:'CRUD'}})
  await click(view,'devtools.codegen.sync')
  expect(api).toHaveBeenCalledWith(root+'/'+id+'/sync',{method:'POST',query:{version:4}})
  await click(view,'devtools.codegen.download')
  expect(api).toHaveBeenCalledWith(root+'/'+id+'/download',{blob:true})
  expect(saveBlob).toHaveBeenCalledWith(zip,'orders.zip')
  await click(view,'devtools.codegen.preview')
  expect(view.text()).toContain('Order.cs')
  expect(view.text()).toContain('Items.vue')
})
it('validates TREE parent choices and writes inactive template fields as null with the catalog version', async () => {
  const columns = ['id','name','parent_id'].map((columnName,i) => ({columnName,propertyName:['Id','Name','ParentId'][i],
    controlType:'Input',queryType:'EQ',inForm:i>0,inList:true}))
  const config = {tableName:'branch',entityName:'Branch',moduleName:'sample',templateCategory:'TREE',
    treeCodeColumn:'id',treeNameColumn:'name',treeParentCodeColumn:'id',columns}
  const table = {id,tableName:config.tableName,config,version:7}
  api.mockResolvedValueOnce({enabled:true}).mockResolvedValueOnce(page(table))
    .mockResolvedValueOnce({table,metadata:{columns}}).mockResolvedValueOnce(table).mockResolvedValueOnce(page(table))
  const view = mount(DatabasePreviewPage,{global})
  await flushPromises()
  await click(view,'devtools.codegen.edit')
  const form = view.getComponent(DynamicFormDialog)
  await view.get('form.form-grid').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledTimes(3)
  expect(form.find('.t-input__extra').exists()).toBe(true)
  form.props('modelValue').treeParentCodeColumn = 'parent_id'
  await view.get('form.form-grid').trigger('submit')
  await flushPromises()
  expect(form.findAll('.t-input__extra').map(v=>v.text())).toEqual([])
  expect(api).toHaveBeenCalledWith('/devtools/codegen/tables/'+id,{method:'PUT',body:{
    ...config,treeParentCodeColumn:'parent_id',version:7,subTableName:null,subTableFkName:null,
  }})
  expect(reservedColumn('created_by_type')).toBe(true)
  expect(templateInput({...config,templateCategory:'CRUD'}).treeNameColumn).toBeNull()
})
it('only offers non-primary child keys of the expected long type, excluding base columns', () => {
  const columns = ['id','tenant_id','order_id','code','pk'].map((columnName,i) =>
    ({columnName,dataType:i===3 ? 'varchar' : 'bigint',isPrimaryKey:i===4}))
  expect(foreignKeys({columns})).toEqual(['order_id'])
})

it('loads SUB choices from compatible imported tables only and ignores late child metadata',async () => {
  const columns = [{columnName:'id',propertyName:'Id',controlType:'Input',queryType:'EQ',inForm:false,inList:true}]
  const table = {id,tableName:'master',version:12,config:{tableName:'master',templateCategory:'SUB',
    entityName:'Order',moduleName:'example',columns}}
  const child = (name:string) => ({id:name,tableName:name,config:{columns:[...columns,{columnName:name+'_ref'}]}})
  const detail = (name:string) => ({table:child(name),metadata:{columns:[{columnName:name+'_ref',dataType:'bigint'}]}})
  let finish!: (result:unknown) => void
  api.mockResolvedValueOnce(page(table,child('first'),child('second'),{id:'4',tableName:'private',config:{columns:[...columns,{columnName:'tenant_id'}]}}))
    .mockImplementationOnce(() => new Promise(resolve => { finish = resolve }))
    .mockResolvedValueOnce(detail('second')).mockResolvedValueOnce(table)
  const view = mount(GeneratorEditor,{global,props:{detail:{table,metadata:{columns}}}})
  await flushPromises()
  const form = view.getComponent(DynamicFormDialog)
  const options = (key:string) => form.props('fields').find(field => field.key === key)?.options?.map(item => item.value)
  expect(options('subTableName')).toEqual(['first','second'])
  form.props('modelValue').subTableName = 'first'
  await flushPromises()
  form.props('modelValue').subTableName = 'second'
  await flushPromises()
  finish(detail('first'))
  await flushPromises()
  expect(options('subTableFkName')).toEqual(['second_ref'])
  form.props('modelValue').subTableFkName = 'second_ref'
  await view.get('form.form-grid').trigger('submit')
  await flushPromises()
  expect(form.findAll('.t-input__extra').map(v=>v.text())).toEqual([])
  expect(api).toHaveBeenLastCalledWith('/devtools/codegen/tables/'+id,{method:'PUT',body:expect.objectContaining({
    templateCategory:'SUB',version:12,subTableName:'second',subTableFkName:'second_ref',treeCodeColumn:null,
  })})
})
it('separates all five HTTP method tags even when the workspace uses a green or red palette', async () => {
  const methods = ['GET','POST','PUT','PATCH','DELETE']
  api.mockResolvedValueOnce([{group:'Audit',items:methods.map(method=>({method,path:'/api/v1/history'}))}])
  const view = mount(InterfaceDocs, {global,attachTo:document.body})
  await flushPromises()
  for (const width of [922,358]) {
    await setRecordWidth(view,width)
    const tags = view.findAll('tbody .t-tag')
    expect(tags.map(tag=>tag.text())).toEqual(methods)
    const themes = tags.map(tag=> {
      expect(tag.classes()).toContain('t-tag--light-outline')
      if (tag.classes().includes('t-tag--primary')) return tag.attributes('data-tone')
      return tag.classes().find(s=>['t-tag--success','t-tag--warning','t-tag--danger'].includes(s))
    })
    expect(themes).toEqual(['t-tag--success','info','t-tag--warning','violet','t-tag--danger'])
  }
})

it('fits the fixed-width API panel and wraps descriptions and permission names without losing text', async () => {
  const summary = '在当前用户授权范围内查询企业操作审计记录并返回关联的执行信息与完整上下文'
  const permissions = ['notification-templates.manage','system.packages.manage']
  api.mockResolvedValueOnce([{group:'Audit',items:[{method:'GET',path:'/api/v1/history',summary,permissions}]}])
  const view = mount(InterfaceDocs, {global,attachTo:document.body})
  await flushPromises()
  for (const width of [922,1330,358]) {
    await setRecordWidth(view,width)
    const columns = view.getComponent(TTable).props('columns')!
    expect(columns.reduce((w,c)=>w+Number(c.width ?? c.minWidth ?? 0),0)).toBeLessThanOrEqual(width)
    expect(columns.slice(-2).map(c=>c.ellipsis)).toEqual([false,false])
    const [detail, grants] = view.findAll('tbody td').slice(-2)
    expect(detail.text()).toBe(summary)
    expect(grants.text()).toBe(permissions.join(', '))
    expect(detail.find('.whitespace-normal.wrap-anywhere').exists()).toBe(true)
    expect(grants.find('wbr').exists()).toBe(true)
  }
})

it('keeps API parameters together at mobile path breaks and preserves the exact copyable route', async () => {
  const path = '/api/v1/audit/correlations/{traceId}'
  const longPath = '/api/v1/' + 'x'.repeat(80) + '/{tenantId}'
  api.mockResolvedValueOnce([{ group:'Audit', items:[path, longPath].map(path => ({ method:'GET', path })) }])
  const view = mount(InterfaceDocs, { global, attachTo:document.body })
  await flushPromises()
  const cells = () => view.findAll('tbody td[data-label="' + t('monitor.path') + '"]')
  await setRecordWidth(view, 358)
  expect(tableColumn(view,'path').ellipsis).toBe(false)
  for (const [index, original] of [path, longPath].entries()) {
    const text = cells()[index].get('[dir="ltr"]')
    const selection = document.createRange()
    selection.selectNodeContents(text.element)
    expect(selection.toString()).toBe(original)
    const breaks = text.findAll('wbr').map(point => {
      selection.setEndBefore(point.element)
      return selection.toString().length
    })
    expect(breaks).toEqual(Array.from(original.matchAll(/\//g), match => match.index + 1))
    expect(text.classes()).toEqual(expect.arrayContaining(['wrap-anywhere', '[word-break:normal]']))
  }
  await setRecordWidth(view, 1346)
  expect(tableColumn(view,'path').ellipsis).toBe(true)
  expect(cells().map(cell => cell.text())).toEqual([path, longPath])
})

it('pages the filtered API catalog locally and resets on group, search and capacity changes', async () => {
  const store = useSessionStore()
  store.current = { ...store.current!, defaultPageSize: 3 }
  const catalog = ['alpha', 'beta'].map(group => ({
    group, items: Array.from({ length: 8 }, (_, i) => ({
      path: '/' + group + '/' + i, method: 'GET', summary: 'Item ' + i, permissions: i % 2 ? ['ops.view'] : [],
    })),
  }))
  api.mockResolvedValueOnce(catalog)
  const view = mount(InterfaceDocs, { global })
  await flushPromises()
  const pager = view.getComponent(ListPagination)
  const table = view.getComponent(AdaptiveTable)
  expect(table.props('rowKey')).toBe('key')
  expect(table.props('data').map(item=>item.key)).toEqual(['GET /alpha/0','GET /alpha/1','GET /alpha/2'])
  expect(view.findAll('.t-table__row--hover')).toHaveLength(0)
  const paths = () => view.findAll('.t-table tbody tr:has(td:nth-child(2))').map(row => row.findAll('td')[1].text())
  expect(pager.props()).toMatchObject({ total: 16, size: 3, page: 1, jumper: true })
  pager.vm.$emit('change', 6)
  await flushPromises()
  expect(paths()).toEqual(['/beta/7'])
  const content = view.get('.t-table__content').element
  content.scrollTop = 240
  await view.get('[data-id="beta"]').trigger('click')
  await flushPromises()
  expect(content.scrollTop).toBe(0)
  expect(pager.props()).toMatchObject({ total: 8, page: 1 })
  expect(paths()).toEqual(['/beta/0', '/beta/1', '/beta/2'])
  pager.vm.$emit('change', 2)
  await flushPromises()
  const input = view.get('.toolbar input')
  content.scrollTop = 200
  await input.setValue('OPS.VIEW')
  await flushPromises()
  expect(content.scrollTop).toBe(0)
  expect(pager.props()).toMatchObject({ total: 4, page: 1 })
  expect(paths()).toEqual(['/beta/1', '/beta/3', '/beta/5'])
  pager.vm.$emit('change', 2)
  await flushPromises()
  pager.vm.$emit('size', 2)
  await flushPromises()
  expect(pager.props()).toMatchObject({ total: 4, size: 2, page: 1 })
  expect(paths()).toEqual(['/beta/1', '/beta/3'])
  await input.setValue('not-found')
  await flushPromises()
  expect(pager.props()).toMatchObject({ total: 0, page: 1 })
  expect(paths()).toEqual([])
  expect(api).toHaveBeenCalledTimes(1)
})
it('clamps local pagination after a refresh removes the last page', async () => {
  const items = Array.from({ length: 21 }, (_, i) => ({ path: '/items/' + i, method: 'GET' }))
  api.mockResolvedValueOnce([{ group: 'docs', items }])
    .mockResolvedValueOnce([{ group: 'docs', items: items.slice(0, 11) }])
  const view = mount(InterfaceDocs, { global })
  await flushPromises()
  const pager = view.getComponent(ListPagination)
  pager.vm.$emit('size', 10)
  await flushPromises()
  pager.vm.$emit('change', 3)
  await flushPromises()
  expect(view.text()).toContain('/items/20')
  await click(view, 'common.refresh')
  expect(pager.props()).toMatchObject({ total: 11, size: 10, page: 2 })
  expect(view.text()).toContain('/items/10')
})
it('keeps the instance and slow query pagers independent', async () => {
  const nodes = Array.from({ length: 21 }, (_, i) => ({ nodeId: 'node-' + i }))
  const slowQueries = Array.from({ length: 22 }, (_, i) => ({ operation: 'query-' + i }))
  api.mockImplementation(async path => path === '/ops/instances' ? nodes :
    path === '/ops/performance' ? { slowQueries } : (runtimeHealth as Row)[path])
  const view = mount(RuntimeOverview, { global })
  await flushPromises()
  const [instances, queries] = view.findAllComponents(ListPagination)
  instances.vm.$emit('change', 2)
  await flushPromises()
  expect(view.text()).toContain('node-20')
  expect(view.text()).not.toContain('query-20')
  queries.vm.$emit('change', 2)
  await flushPromises()
  expect(view.text()).toContain('query-21')
  expect(instances.props()).toMatchObject({ total: 21, page: 2 })
})
it('localizes the intranet region in the account and online session tables without replacing place names', async () => {
  const intranet = {sid:'s1',userId:'5',account:'local',isIntranet:true,ipRegion:' 内网 '}
  const named = {...intranet,sid:'s2',account:'named',ipRegion:'Hangzhou'}
  api.mockResolvedValueOnce([intranet,named]).mockResolvedValueOnce(page(intranet,named)).mockResolvedValueOnce(intranet)
  const sessions = mount(EmployeeSessions,{global,props:{employee:{id:'5',account:'local'}}})
  await flushPromises()
  const online = mount(OperationsPage,{global,props:{online:true}})
  await flushPromises()
  for (const view of [sessions,online]) {
    expect(view.get('tbody').text()).toContain('Intranet')
    expect(view.get('tbody').text()).toContain('Hangzhou')
    expect(view.get('tbody').text()).not.toContain('内网')
  }
  expect(online.get('tbody .boolean-tag.t-tag--primary.t-tag--light-outline:not(.t-size-s)').text()).toBe(t('common.yes'))
  await click(online,'common.detail')
  const details = online.get('.client-details')
  expect(details.findAll('dt').map(item => item.text()).slice(2, 4)).toEqual([t('operations.onlineUsers.ip'), t('monitor.ipRegion')])
  expect(details.findAll('dd').slice(2, 4).map(item => item.text())).toEqual(['—', 'Intranet'])
})
it.each(['zh-CN','en-US'])('places the masked sign-in IP before its region in all session lists without granting disclosure in %s', async language => {
  localeState.code = language
  const rows = [
    { sid:'one', account:'Member', ip:'192.0.*.*', ipRegion:'Hangzhou' },
    { sid:'two', account:'Member', ip:null },
  ]
  api.mockResolvedValueOnce(page(...rows)).mockResolvedValueOnce(rows).mockResolvedValueOnce(page(...rows)).mockResolvedValueOnce(rows[0])
  const online = mount(OperationsPage, { global, attachTo:document.body, props:{ online:true } })
  await flushPromises()
  const personal = mount(EmployeeSessions, { global, attachTo:document.body, props:{ employee:{ id, account:'Member' } } })
  await flushPromises()
  const department = mount(EmployeeSessions, { global, attachTo:document.body, props:{ orgId:id } })
  await flushPromises()
  const label = t('operations.onlineUsers.ip')
  const cells = 'tbody td[data-label="' + label + '"]'
  for (const view of [online, personal, department]) {
    const columns = view.getComponent(TTable).props('columns')!
    const index = columns.findIndex(col => col.colKey === 'ipRegion')
    expect(columns[index - 1]).toMatchObject({ colKey:'ip', title:label, ellipsis:false })
    expect(view.findAll(cells).map(cell => cell.text())).toEqual(['192.0.*.*', '—'])
    await setRecordWidth(view,358)
    expect(view.findAll(cells).map(cell => cell.text())).toEqual(['192.0.*.*', '—'])
    expect(tableColumn(view,'ip').width).toBeUndefined()
    expect(view.text()).not.toContain(t('audit.revealIp'))
  }
  await click(online,'common.detail')
  expect(online.get('.client-details').text()).toContain('192.0.*.*')
  expect(online.get('.modal').text()).not.toContain(t('audit.revealIp'))
  expect(dialogs.confirmAction).not.toHaveBeenCalled()
  expect(api.mock.calls.some(([path]) => path.endsWith('/reveal-ip'))).toBe(false)
})

it('confirms a single authorized online session IP disclosure without changing the list or retaining it on reopen', async () => {
  type Reveal = paths['/api/v1/ops/online-users/{sid}/reveal-ip']['post']
  expectTypeOf<Reveal['parameters']['path']>().toEqualTypeOf<{ sid:string }>()
  expectTypeOf<Reveal['responses'][200]['content']['application/json']['data']>().toEqualTypeOf<AuditAddress | undefined>()
  const store = useSessionStore()
  store.current = { ...store.current!, permissions:['ops.view','audit.ip'] }
  const row = { sid:'a/b?x+2', account:'Member', ip:'192.0.*.*', ipRegion:'Hangzhou' } satisfies OnlineUser
  const url = '/ops/online-users/' + encodeURIComponent(row.sid)
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce(row).mockResolvedValueOnce({ ip:'192.0.2.71' }).mockResolvedValueOnce(row)
  const view = mount(OperationsPage, { global, props:{ online:true } })
  await flushPromises()
  await click(view,'common.detail')
  expect(api).toHaveBeenLastCalledWith(url)
  expect(view.get('.modal').text()).toContain(row.ip)
  expect(button(view,'audit.revealIp').find('svg').exists()).toBe(true)
  vi.mocked(dialogs.confirmAction).mockRejectedValueOnce('cancel')
  await click(view,'audit.revealIp')
  expect(dialogs.confirmAction).toHaveBeenCalledWith(t('wave.ipWarning'),t('form.confirm'),t('form.confirm'))
  expect(api).toHaveBeenCalledTimes(2)
  await click(view,'audit.revealIp')
  expect(api).toHaveBeenLastCalledWith(url + '/reveal-ip',{ method:'POST' })
  expect(view.get('.modal').text()).toContain('192.0.2.71')
  expect(view.get('tbody').text()).toContain('192.0.*.*')
  expect(view.get('tbody').text()).not.toContain('192.0.2.71')
  expect(view.text()).not.toContain(t('audit.revealIp'))
  view.getComponent(PageDialog).vm.$emit('close')
  await flushPromises()
  await click(view,'common.detail')
  expect(view.get('.modal').text()).toContain('192.0.*.*')
  expect(view.text()).not.toContain('192.0.2.71')
  expect(api.mock.calls.filter(([path]) => path.endsWith('/reveal-ip'))).toHaveLength(1)
})

it.each(['personal','department'])('reveals only the selected %s session and clears IPv6 plaintext on permission loss', async scope => {
  const store = useSessionStore()
  store.current = { ...store.current!, permissions:['user.sessions','audit.ip'] }
  const full = '2001:0db8:abcd:ef09:1234:5678:90ab:cdef'
  const rows = [{ sid:'v6',ip:'****' }, { sid:'v4',ip:'192.0.*.*' }, { sid:'empty',ip:' ' }, { sid:' ',ip:'****' }]
  const personal = scope === 'personal'
  api.mockResolvedValueOnce(personal ? rows : page(...rows)).mockResolvedValueOnce({ ip:full })
  const props = personal ? { employee:{ id,account:'Member' } } : { orgId:id }
  const view = mount(EmployeeSessions,{ global,props,attachTo:document.body })
  await flushPromises()
  await setRecordWidth(view,358)
  const cells = () => view.findAll('tbody td[data-label="' + t('operations.onlineUsers.ip') + '"]')
  expect(cells().map(cell => cell.find('button').exists())).toEqual([true,true,false,false])
  expect(cells()[2].text()).toBe('—')
  await cells()[0].get('button').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/ops/online-users/v6/reveal-ip',{ method:'POST' })
  expect(cells()[0].text()).toBe(full)
  expect(cells()[0].get('[dir="ltr"]').classes()).toContain('wrap-anywhere')
  expect(cells()[1].text()).toContain('192.0.*.*')
  expect(rows[0].ip).toBe('****')
  store.current = { ...store.current!, permissions:['user.sessions'] }
  await flushPromises()
  expect(cells()[0].text()).toBe('****')
  expect(view.text()).not.toContain(t('audit.revealIp'))
  expect(view.text()).not.toContain(full)
})

it('refuses missing masks, stale confirmations and late responses when a session cell is reused', async () => {
  const store = useSessionStore()
  store.current = { ...store.current!, permissions:['audit.ip'] }
  const view = mount(SessionIp, { props:{ client:{ sid:'first', ip:'192.0.2.71' } } })
  expect(view.text()).toBe('—')
  expect(view.find('button').exists()).toBe(false)
  await view.setProps({ client:{ sid:'first', ip:'192.0.*.*' } })
  let accept!: () => void
  vi.mocked(dialogs.confirmAction).mockImplementationOnce(() => new Promise<void>(resolve => { accept = resolve }))
  await click(view,'audit.revealIp')
  store.current = { ...store.current!, permissions:[] }
  accept()
  await flushPromises()
  expect(api).not.toHaveBeenCalled()
  store.current = { ...store.current!, permissions:['audit.ip'] }
  await flushPromises()
  let finish!: (result:AuditAddress) => void
  api.mockImplementationOnce(() => new Promise<AuditAddress>(resolve => { finish = resolve }))
  await click(view,'audit.revealIp')
  await view.setProps({ client:{ sid:'second',ip:'198.51.*.*' } })
  finish({ ip:'192.0.2.71' })
  await flushPromises()
  expect(api).toHaveBeenCalledOnce()
  expect(view.text()).toContain('198.51.*.*')
  expect(view.text()).not.toContain('192.0.2.71')
  api.mockResolvedValueOnce({ ip:'198.51.100.33' })
  await click(view,'audit.revealIp')
  expect(view.text()).toContain('198.51.100.33')
  store.epoch++
  await flushPromises()
  expect(view.text()).not.toContain('198.51.100.33')
})
it('keeps the mask after a refused IP request and avoids duplicate audit submissions', async () => {
  const store = useSessionStore()
  store.current = { ...store.current!, permissions:['audit.ip'] }
  const view = mount(SessionIp, { props:{ client:{ sid:'account-session',ip:'203.0.*.*' } } })
  api.mockRejectedValueOnce(new ApiError(403,{})).mockResolvedValueOnce({ ip:null })
  const reveal = button(view,'audit.revealIp')
  await Promise.all([reveal.trigger('click'), reveal.trigger('click')])
  await flushPromises()
  expect(dialogs.confirmAction).toHaveBeenCalledOnce()
  expect(api).toHaveBeenCalledOnce()
  expect(view.text()).toContain('203.0.*.*')
  await click(view,'audit.revealIp')
  expect(api).toHaveBeenCalledTimes(2)
  expect(view.text()).toBe('—')
})

it('marks only the current session among sessions for the same account', async () => {
  localeState.code = 'zh-CN'
  api.mockResolvedValueOnce([
    { sid: 'other', account: 'admin', isCurrent: false },
    { sid: 'current', account: 'admin', isCurrent: true },
  ])
  const view = mount(EmployeeSessions, { global, props: { employee: { id: '1', account: 'admin' } } })
  await flushPromises()
  const [other, current] = view.findAll('.t-table tbody tr')
  expect(other.find('.t-tag').exists()).toBe(false)
  expect(current.get('.t-tag').text()).toBe('当前会话')
  expect(view.find('.table-action').exists()).toBe(false)
})
it('protects the current session while allowing another account to be signed out', async () => {
  api.mockResolvedValueOnce(page(
    { sid: 'current', userId: '1', account: 'admin', isCurrent: true },
    { sid: 'other', userId: id, account: 'member', isCurrent: false },
  ))
  const view = mount(EmployeeSessions, { global })
  await flushPromises()
  const [current, other] = view.findAll('.t-table tbody tr')
  expect(current.get('.t-tag').text()).toBe(t('operations.onlineUsers.current'))
  expect(current.find('.table-action').exists()).toBe(false)
  expect(other.find('.t-tag').exists()).toBe(false)
  expect(other.get('.table-action').attributes('aria-label')).toBe(t('operations.onlineUsers.end'))
})
it('pages a single account’s sessions without requesting a second server page', async () => {
  api.mockResolvedValueOnce(Array.from({ length: 21 }, (_, i) => ({ sid: String(i), account: 'user' })))
  const view = mount(EmployeeSessions, { global, props: { employee: { id, account: 'user' } } })
  await flushPromises()
  const pager = view.getComponent(ListPagination)
  expect(pager.props()).toMatchObject({ total: 21, page: 1, size: 20 })
  pager.vm.$emit('change', 2)
  await flushPromises()
  expect(view.findAll('.t-table tbody tr')).toHaveLength(1)
  expect(api).toHaveBeenCalledTimes(1)
})
it('exports the API catalog using the metadata download endpoint',async () => {
  const blob = new Blob(['[]'])
  api.mockResolvedValueOnce([]).mockResolvedValueOnce(blob)
  const view = mount(InterfaceDocs,{global})
  await flushPromises()
  await click(view,'wave.apiExport')
  expect(api).toHaveBeenCalledWith('/ops/interface-docs/export',{blob:true})
  expect(saveBlob).toHaveBeenCalledWith(blob,'interfaces.json')
})
it('queries session detail separately and applies tenant and user limits to the list', async () => {
  const row = {sid:'session-test',account:'demo',browser:'Firefox',operatingSystem:'Windows',ipRegion:'QA Region',isIntranet:false,userId:'885239092219974',tenantId:id,tenantName:'Northwind',isCurrent:true}
  const store = useSessionStore()
  store.current = {...store.current!,permissions:[...store.current!.permissions,'system.tenants.view','user.view']}
  api.mockImplementation(async path=>path==='/tenants'?page({id,name:'Northwind'}):path==='/users/options'?[{id:'32',name:'Alex'}]:path.endsWith('/session-test')?row:page(row))
  const view = mount(OperationsPage,{global,props:{online:true}})
  await flushPromises()
  const [tenant, user] = view.findAllComponents(AdaptiveSelect)
  tenant.vm.$emit('visible-change',true)
  user.vm.$emit('visible-change',true)
  await flushPromises()
  expect(selectOptions(tenant)[0]).toMatchObject({value:id,label:'Northwind'})
  expect(selectOptions(user)[0]).toMatchObject({value:'32',label:'Alex'})
  tenant.vm.$emit('update:modelValue',id)
  user.vm.$emit('update:modelValue','32')
  await view.get('form.toolbar').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/ops/online-users',{signal:expect.any(AbortSignal),query:{page:1,userId:'32',tenantId:id}})
  await click(view,'common.detail')
  expect(api).toHaveBeenLastCalledWith('/ops/online-users/session-test')
  for (const scope of ['.modal .client-details','.t-table']) {
    expect(view.get(`${scope} .boolean-tag.t-tag--default.t-tag--light-outline:not(.t-size-s)`).text()).toBe(t('common.no'))
  }
  for (const value of ['Northwind','Firefox','Windows','QA Region',t('common.no')]) {
    expect(view.get('.modal').text()).toContain(value)
    expect(view.get('.t-table').text()).toContain(value)
  }
  expect(view.get('.modal').text()).not.toMatch(/\d{15}/)
  expect(view.get('tbody').text()).not.toMatch(/\d{15}/)
  expect(view.get('.modal button').attributes('disabled')).toBeDefined()
})
it('generates binary responses for the configuration ZIP and documentation exports', () => {
  expectTypeOf<paths[`/api/v1/devtools/codegen/tables/{id}/download`]['get']['responses'][200]['content']['application/zip']>().toEqualTypeOf<Blob>()
  expectTypeOf<paths[`/api/v1/ops/interface-docs/export`]['get']['responses'][200]['content']['application/json']>().toEqualTypeOf<Blob>()
})

it('localizes audit entities, relation fields, status changes and booleans without losing resolved names', () => {
  localeState.code = 'zh-CN'
  expect(['Position','Organization','User','Role','RoleOrg','UserOrganization','UserRole','UserPosition','FileObject',
    'Menu','Tenant','TenantPackage','DictType','DictItem','Notice','AuthProvider','NotificationRule','NotificationTemplate']
    .map(entity => changeLabel(entity,true))).toEqual(['岗位','组织','账号','角色','角色组织权限','附属组织','账号角色','账号岗位',
      '文件','菜单','租户','租户套餐','字典类型','字典项','公告','认证源','通知规则','消息模板'])
  expect(['parentId','sortNo','isDeleted','posId','posIds','orgId','extraOrgIds','roleIds','leaderUserId','enabled']
    .map(key => changeLabel(key))).toEqual(['上级组织','排序','已删除','主岗位','岗位','所属组织','附属组织','分配角色','负责人','启用状态'])
  expect([2,'1',0].map(v => changeValue('status',v))).toEqual(['停用','启用','0'])
  expect([true,false,null].map(v => changeValue('isDeleted',v))).toEqual(['是','否','—'])
  expect(changeValue('posId','123','架构师')).toBe('架构师')
  expect(changeValue('tenantId','885239092219977')).toBe('—')
  expect(changeValue('traceId','885239092219978')).toBe('885239092219978')
  expect(changeValue('roleIds',['885239092219979'])).toBe('—')
  expect(changeValue('sortNo',2)).toBe('2')
  for (const timestamp of ['2027-03-28T09:38:58.339392Z','2027-03-28T17:38:58+08:00']) {
    expect(changeValue('expireTime',timestamp)).toBe(dateTime(timestamp))
    expect(changeValue('expireTime',timestamp)).not.toContain('T')
  }
})

it('masks internal keys in task summaries, expanded JSON and plain messages without dropping the diagnostic trace', async () => {
  const tenantId = '885239092219973'
  const traceId = 'trace-885239092219974'
  const data = {tenantId,traceId,nested:{logId:Number(tenantId)},count:0}
  const view = mount(TaskMessage,{props:{message:JSON.stringify(data)}})
  expect(view.get('.task-summary').text()).toBe(t('space.tenant')+' — · '+t('audit.traceId')+' '+traceId+' …')
  expect(view.text()).not.toContain(tenantId)
  expect(view.text()).toContain(traceId)
  await view.setProps({detailed:true})
  expect(JSON.parse(view.get('pre').text())).toEqual({tenantId:'—',traceId,nested:{logId:'—'},count:0})
  await view.setProps({message:'task '+tenantId})
  expect(view.text()).toBe('task —')
})

it.each(['zh-CN','en-US'])('localizes task hover times and avoids repeating successful outcomes in %s',async language=>{
  localeState.code=language
  const data={enabledCount:8,disabledCount:1,expiring30DaysCount:6,asOfTime:'2026-12-29T01:02:03.1234567Z'}
  const view=mount(TaskMessage,{props:{message:JSON.stringify(data)},global:{stubs:{
    TTooltip:{template:'<div><slot/><aside><slot name="content"/></aside></div>'},
  }}})
  expect(view.get('aside').text()).toContain(t('expiry.EXPIRING_30D')+' 6')
  expect(view.get('aside').text()).toContain(dateTime(data.asOfTime))
  expect(view.get('aside').text()).not.toContain(data.asOfTime)
  expect(view.text()).not.toMatch(/enabledCount|expiring30DaysCount/)
  await view.setProps({message:'OK',status:'SUCCESS',detailed:true})
  expect(view.find('.t-tag').exists()).toBe(false)
  expect(view.text()).toBe('')
  await view.setProps({message:'extra diagnostic'})
  expect(view.text()).toBe('extra diagnostic')
})

it('summarizes structured task messages, shows complete JSON in details and preserves plain messages', async () => {
  localeState.code = 'zh-CN'
  const data = { enabledCount:2, disabledCount:0, timeZone:'Asia/Shanghai' }
  const view = mount(TaskMessage, { props:{ message:JSON.stringify(data) } })
  expect(view.get('.task-summary').text()).toBe('已启用 2 · 已停用 0 …')
  await view.setProps({ detailed:true })
  expect(view.get('pre').text()).toBe(JSON.stringify(data,null,2))
  await view.setProps({ message:'{malformed' })
  expect(view.text()).toBe('{malformed')
  await view.setProps({ message:'OK' })
  expect(view.text()).toBe(t('status.SUCCESS'))
})

it.each([
  ['zh-CN','组织 研发部 · 名称','组织 · 名称'],
  ['en-US','Organization 研发部 · Name','Organization · Name'],
])('shows audit entity and field labels without primary keys in %s', (code, named, unnamed) => {
  localeState.code = code
  const change = { entity:'Organization', field:'name' }
  const id = '882619291902021'
  const changesJson = JSON.stringify([{ ...change, id, entityLabel:'研发部' }, { ...change, id }, change])
  const view = mount(LogDetail, { global, props:{ log:{changesJson}, base:'/audit', allowIp:false } })
  expect(view.findAll('.audit-changes tbody tr').map(row => row.findAll('td').slice(0,2).map(td=>td.text()).join(' · '))).toEqual([named, unnamed, unnamed])
  expect(view.text()).not.toContain(id)
})

it.each(['zh-CN','en-US'])('covers the audited action, controller and entity names in %s', language=>{
  localeState.code = language
  const actions = {
    VERIFY:'audit.verifyCaptcha', VERIFYPASSWORD:'audit.verifyPassword', PREFER:'audit.setLanguage',
    ADDITEM:'dictionary.addItem', UPDATEITEM:'dictionary.editItem', DELETEITEM:'audit.deleteItem',
    ADDTYPE:'dictionary.addType', UPDATETYPE:'dictionary.editType', DELETETYPE:'audit.deleteType',
    USERSTATUS:'audit.userStatus', ORGSTATUS:'audit.orgStatus', ROLESTATUS:'audit.roleStatus',
    POSITIONSTATUS:'audit.positionStatus', PACKAGESTATUS:'audit.packageStatus',
    PREVIEW:'common.preview', QUERY:'openapi.query', UPDATEFEATURES:'audit.updateFeatures',
    BATCH:'audit.batchTranslations', SELECT:'storage.setDefault', SYNCAMAP:'regions.sync',
    RENDER:'wave.render', REMOVE:'common.delete',
  }
  for (const [code,key] of Object.entries(actions)) {
    expect(actionLabel(code)).toBe(t(key))
    expect(actionLabel(code)).not.toBe(key)
  }
  const resources = {
    Auth:'audit.authResource', Reports:'insights.reports', PrintTemplates:'printing.templates.title', OpenApps:'openapi.apps.title',
    AuthProviders:'authx.sources', Dict:'configuration.dictionaries.title', LanguageTexts:'settings.translations',
    Storage:'platform.storage', Exports:'common.export', OpenPolicies:'openapi.settings.title', Preferences:'workspace.preferences',
    Languages:'localization.system.title', SiteSettings:'site.settings', EmployeeAccount:'organization.users.title',
    ExternalAuth:'audit.externalAuthResource', RoleMembers:'audit.roleMembersResource', Imports:'settings.import',
    Notifications:'workspace.notifications', Workbench:'workbench.home.title', ReportDatasets:'reports.datasets.title',
    ReminderSettings:'wave.reminders', Monitoring:'monitor.title', Archive:'operations.task.log_archive',
    OpenDirectory:'integrations.catalog', OpenGateway:'audit.openGatewayResource', SignedAuditLogs:'monitor.audit',
    SignedParameters:'settings.parameters',
  }
  for (const [code,key] of Object.entries(resources)) {
    expect(resourceLabel(code)).toBe(t(key))
    expect(resourceLabel(code)).not.toBe(key)
  }
  for (const entity of [
    'TenantFeatureGrantHistory','ReportDefinition','PrintTemplate','PrintTemplateVersion','OpenApiApp','UserPreference',
    'GeneratorTable','FormSchema','ReportDataset','ReportDatasetGrant','UserIdentity','UserShortcut','LockHistory',
    'AccountChallenge','Notification','NoticeRead','NoticeReceipt','ExpiryPlan','ExpiryDelivery',
    'OpenApiCallLog','OpenCallItem','OpenRequest',
  ]) {
    expect(changeLabel(entity,true)).not.toBe(entity)
    expect(resourceLabel(entity)).toBe(changeLabel(entity,true))
  }
})
it('uses localized audit entities and actions, retaining custom names and unknown codes', () => {
  localeState.code = 'zh-CN'
  expect(resourceLabel('Organizations')).toBe('组织架构')
  expect(resourceLabel('Role')).toBe('角色')
  expect(actionLabel('EDITORG')).toBe('编辑组织')
  expect(resourceLabel('tenant_expiry')).toBe('租户到期提醒统计')
  expect(taskLabel('tenant_expiry','自定义任务名')).toBe('自定义任务名')
  const previous = localeState.texts
  try {
    localeState.texts = {'operations.task.tenant_expiry':'Updated reminder'}
    expect(resourceLabel('tenant_expiry')).toBe('Updated reminder')
    expect(taskLabel('tenant_expiry','tenant_expiry')).toBe('Updated reminder')
    expect(taskLabel('tenant_expiry','Named task')).toBe('Named task')
  } finally { localeState.texts = previous }
  expect(taskLabel('other_job')).toBe('—')
  expect(actionLabel('UNKNOWN')).toBe('—')
})
it.each([
  ['zh-CN','定时调度','成功','失败','信息'],
  ['en-US','Scheduled','Success','Failure','Info'],
])('labels runtime actions, results and levels and separates changes from IP in %s', async (code, action, success, failure, info) => {
  localeState.code = code
  const log = { action:'SCHEDULED', detail:'SUCCESS', level:'INFO', browser:'Edge', operatingSystem:'Linux', ipRegion:null, isIntranet:true }
  const view = mount(LogDetail,{global,props:{log,base:'/audit',allowIp:true}})
  expect(view.get('.log-action').text()).toBe(action)
  expect(view.get('.log-message').text()).toBe(success)
  expect(view.get('.log-level').text()).toBe(info)
  const details = view.get('.client-details')
  expect(details.findAll('dd').map(node => node.text())).toEqual(['Edge','Linux',t('monitor.intranet'),t('common.yes')])
  expect(details.get('.boolean-tag.t-tag--primary.t-tag--light-outline:not(.t-size-s)').text()).toBe(t('common.yes'))
  await view.setProps({log:{...log,isIntranet:null}})
  expect(details.find('.t-tag').exists()).toBe(false)
  expect(details.findAll('dd').at(-1)?.text()).toBe('—')
  expect(view.get('.detail + h3').element.previousElementSibling?.textContent).toContain(t('audit.revealIp'))
  expect(view.get('.detail + h3').text()).toBe(t('audit.changeDetails'))
  expect(view.get('.detail + h3 + .table-empty[role=status]').text()).toBe(t('common.noRecords'))
  expect(view.findComponent(AdaptiveTable).exists()).toBe(false)
  expect(view.findComponent(ListPagination).exists()).toBe(false)
  await view.setProps({log:{ ...log,detail:'FAILED' }})
  expect(view.get('.log-message').text()).toBe(failure)
  await view.setProps({log:{ ...log,detail:'custom message' }})
  expect(view.text()).toContain('custom message')
})

it('keeps the nine execution columns and grouped history actions while paging filtered server results',async()=>{
  const session = useSessionStore()
  Object.assign(session.dicts,{
    log_source:[{value:'LIVE',label:'Live data'}],
    task_trigger_type:[{value:'MANUAL_RETRY',label:'On demand retry'}],
    task_result:[{value:'SKIPPED_LOCKED',label:'Already running'}],
  })
  const row = {id,triggerType:'MANUAL_RETRY',status:'SKIPPED_LOCKED',source:'LIVE',durationMs:0,message:'Batch completed',nodeId:'cluster-a',traceId:'trace-x'}
  api.mockResolvedValue({...page(row),total:57})
  const view=mount(TaskExecutionHistory,{global,props:{id,name:'Test schedule'}})
  await flushPromises()
  const history=view.get('.task-runs')
  const widths=history.findAll('colgroup col').map(col=>col.attributes('width') ?? col.element.getAttribute('style'))
  expect(widths[3]).toContain('220')
  expect(widths[5]).toContain('192')
  expect(widths[6]).toContain('180')
  expect(history.findAll('thead th').map(cell=>cell.text())).toEqual([
    'common.result','wave.trigger','audit.source','operations.executionInstance','operations.summary','audit.traceId','operations.startedAt','operations.duration','common.actions',
  ].map(key=>t(key)))
  expect(history.findAll('tbody tr')).toHaveLength(1)
  expect(history.text()).toContain('On demand retry')
  expect(history.text()).toContain('0 ms')
  expect(history.text()).not.toMatch(/MANUAL_RETRY|SKIPPED_LOCKED|\d{15}/)
  expect(view.find('article').exists()).toBe(false)
  expect(button(view,'common.refresh').element.parentElement).toBe(button(view,'common.search').element.parentElement)
  for(const field of view.findAllComponents(SysDict)) {
    const code=field.props('code')
    const select=field.getComponent(AdaptiveSelect)
    const choice=session.dicts[code][0]
    expect(selectOptions(select)[0]).toMatchObject(choice)
    select.vm.$emit('update:modelValue',choice.value)
  }
  await view.get('form').trigger('submit')
  await flushPromises()
  view.getComponent(ListPagination).vm.$emit('change',2)
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[1]?.query).toMatchObject({source:'LIVE',triggerType:'MANUAL_RETRY',result:'SKIPPED_LOCKED',page:2})
})

// 新建画布沿用传入的纸张尺寸，不能复用编辑场景中模拟撤销的 A4 快照。
function mountNewTemplate() {
  return mount(TemplateDesigner,{props:{sources:[]},global:{stubs:{
    ...global.stubs, HiprintFrame:{...hipFrame, methods:{serialize(this:{layoutJson:string}){return this.layoutJson}}},
  }}})
}

it('initializes a new hiprint canvas only after both dictionary choices are explicit',async()=>{
  const session=useSessionStore()
  session.dicts.print_paper_size=[{value:'LETTER',label:'US stationery'},{value:'A5',label:'Custom A5'}]
  session.dicts.print_orientation=[{value:'LANDSCAPE',label:'Wide page'}]
  const view=mountNewTemplate()
  await flushPromises()
  expect(view.find('.hip-stub').exists()).toBe(false)
  expect(button(view,'printing.draft').attributes('disabled')).toBeDefined()
  const select=(code:string)=>view.findAllComponents(SysDict).find(item=>item.props('code')===code)!.getComponent(AdaptiveSelect)
  expect(selectOptions(select('print_paper_size')).map(item=>item.label)).toEqual(['US stationery','Custom A5'])
  select('print_paper_size').vm.$emit('update:modelValue','A5')
  await flushPromises()
  expect(view.find('.hip-stub').exists()).toBe(false)
  select('print_orientation').vm.$emit('update:modelValue','LANDSCAPE')
  await flushPromises()
  const frame=view.getComponent({name:'HiprintFrame'})
  expect(JSON.parse(frame.props('layoutJson')).panels[0]).toMatchObject({width:210,height:148})
  expect(api).not.toHaveBeenCalled()
})

it('uses enabled paper defaults only when explicitly set in the dictionary',async()=>{
  const session=useSessionStore()
  session.dicts.print_paper_size=[{value:'A4',label:'Unavailable',isDefault:true,status:2},{value:'A3',label:'Large page',isDefault:true}]
  session.dicts.print_orientation=[{value:'PORTRAIT',label:'Vertical',isDefault:true}]
  const view=mountNewTemplate()
  await flushPromises()
  expect(JSON.parse(view.getComponent({name:'HiprintFrame'}).props('layoutJson')).panels[0]).toMatchObject({width:297,height:420})
})

it.each([
  ['zh-CN','春季研讨会嘉宾证领用 · 会务用品发放核准 · 超级管理员'],
  ['zh-CN','闭幕会工具交接'],
  ['en-US','Spring seminar guest badge collection · Conference supplies approval · Administrator'],
  ['en-US','Closing handover'],
])('separates the selected print record and actions on a phone (%s, %s)',async(code,label)=>{
  localeState.code=code
  const record='987654321012345678'
  const row={id,name:'Preview',binding:{type:'oa'},layoutJson:printDoc}
  api.mockImplementation(async path=>path.endsWith('/record-options')
    ? page({value:record,label}) : {layoutJson:printDoc,printData:{title:label}})
  const view=mount(PrintSnapshot,{global,props:{row,history:false}})
  await flushPromises()
  await click(view,'form.pick')
  await click(view,'form.confirm')
  const picker=view.get('.print-record-picker')
  expect(picker.classes()).toContain('grid-cols-1')
  expect(picker.get('strong').text()).toBe(label)
  expect(picker.get('strong').element.parentElement).toBe(picker.element)
  expect(picker.get('strong').element.nextElementSibling?.querySelectorAll('button')).toHaveLength(2)
  expect(picker.text()).not.toContain(record)
  await click(view,'common.preview')
  expect(view.find('.hip-stub').exists()).toBe(true)
  await click(view,'appearance.clear')
  expect(picker.get('strong').text()).toBe('—')
  expect(view.find('.hip-stub').exists()).toBe(false)
})

it('picks an authorized draft record by name and search while keeping the internal value off screen',async()=>{
  const record='987654321012345678'
  const row={id,name:'Draft',binding:{type:'oa'},layoutJson:printDoc}
  const url='/print-templates/'+id
  api.mockImplementation(async (path,opts)=>{
    if(path.endsWith('/preview')) return {layoutJson:printDoc,printData:{title:'Approved'}}
    if(!opts?.query?.keyword) return {...page({value:record,label:record}),total:40}
    return {...page({value:record,label:'Approved travel'}),total:40}
  })
  const view=mount(PrintSnapshot,{global,props:{row,history:false}})
  await flushPromises()
  await click(view,'form.pick')
  expect(api.mock.calls.at(-1)?.[0]).toBe(url+'/record-options')
  expect(api.mock.calls.at(-1)?.[1]?.query).not.toHaveProperty('versionId')
  expect(view.text()).not.toContain(record)
  expect(button(view,'form.confirm').attributes('disabled')).toBeDefined()
  await view.get('form.toolbar input').setValue('  travel  ')
  await view.get('form.toolbar').trigger('submit')
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[1]?.query).toMatchObject({keyword:'travel',page:1})
  view.getComponent(ListPagination).vm.$emit('change',2)
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[1]?.query).toMatchObject({keyword:'travel',page:2})
  await click(view,'form.confirm')
  expect(view.text()).toContain('Approved travel')
  expect(view.text()).not.toContain(record)
  expect(view.find('.hip-stub').exists()).toBe(false)
  await click(view,'common.preview')
  expect(api.mock.calls.at(-1)).toEqual([url+'/preview',{method:'POST',body:{recordId:record,layoutJson:printDoc,sampleData:undefined}}])
  await click(view,'appearance.clear')
  expect(view.find('.hip-stub').exists()).toBe(false)
})

it.each([null, '  ', '12345', '885239092219973', 'User (885239092219973)'])('masks missing and numeric change actors (%s)', name => {
  const row = {createdBy:'885239092219974', updatedBy:'885239092219975', createdByName:name, updatedByName:name}
  const view = mount(ChangeRecord, { props:{row} })
  const values = view.findAll('dd')
  expect([values[0].text(), values[2].text()]).toEqual(['—','—'])
  expect(view.text()).not.toMatch(/\d{15}/)
  view.unmount()
})

it('keeps the remaining measure input mounted across visual edits and never serializes animation keys',async()=>{
  const aggregates = [{function:'count',alias:'first'}, {function:'count',alias:'second'}]
  const view = mount(ReportDesigner,{global,props:{dataset:library,limits:budget,pending:false,modelValue:{aggregates}}})
  const [first,second] = view.findAll('.measure')
  const input = second.get<HTMLInputElement>('input[placeholder="'+t('wave.alias')+'"]')
  await input.setValue('remaining')
  await first.get('button.t-button--theme-danger').trigger('click')
  expect(view.findAll('.measure')).toHaveLength(1)
  expect(view.get('.measure').element).toBe(second.element)
  expect(input.element.value).toBe('remaining')
  expect(view.emitted('update:modelValue')!.at(-1)![0]).toEqual({aggregates:[{function:'count',alias:'remaining'}]})
})
