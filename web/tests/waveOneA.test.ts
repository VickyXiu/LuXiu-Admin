import AdaptiveSelect from '../src/components/AdaptiveSelect'
import * as dialogs from '../src/components/confirmAction'
import { tableColumn, selectOptions } from './controlQueries'
import { actionName, moreItem, clickAction } from './rowActions'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount, RouterLinkStub, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { providerIcons } from '../src/modules/tenancy/components/AuthProviderIcon.vue'
import { DatePicker as TDatePicker, Input as TInput, Textarea as TTextarea, InputNumber as TInputNumber, Switch as TSwitch, MessagePlugin } from 'tdesign-vue-next'
import { useSessionStore, type Identity, type Menu } from '../src/modules/tenancy/composables/sessionStore'
import { ApiError, request, type Row } from '../src/utils/apiClient'
import { t } from '../src/modules/configuration/composables/messageStore'
import MultiLangInput from '../src/modules/configuration/components/MultiLangInput.vue'
import { localeState } from '../src/modules/configuration/composables/messageStore'
import { labelKey, payload } from '../src/modules/organization/model/resources'
import DirectoryPage from '../src/modules/organization/pages/DirectoryPage.vue'
import MenuIconPicker from '../src/components/icons/MenuIconPicker.vue'
import { customIcons } from '../src/components/icons/customIcons'
import { iconNames } from '../src/components/icons/iconRegistry'
import { ref } from 'vue'
import { tableStripeKey } from '../src/hooks/workspaceState'
import MenuChoices from '../src/modules/configuration/components/MenuChoices.vue'
import MenuTypeBadge from '../src/modules/configuration/components/MenuTypeBadge.vue'
import RecordDetails from '../src/modules/organization/components/RecordDetails.vue'
import RecordEditor from '../src/modules/organization/components/RecordEditor.vue'
import DynamicFormDialog from '../src/components/DynamicFormDialog.vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import EmailLinkPage from '../src/modules/tenancy/pages/EmailLinkPage.vue'
import EmployeeActions from '../src/modules/organization/components/EmployeeActions.vue'
import PermissionScopes from '../src/modules/organization/components/PermissionScopes.vue'
import SysDict from '../src/components/SysDict.vue'
import { contextMenu, fallbackMenu } from '../src/layout/contextMenu'

vi.mock('../src/utils/apiClient', async orig => ({ ...await orig<typeof import('../src/utils/apiClient')>(), request:vi.fn(),
  readPaginationConfiguration:() => ({ defaultSize:10, maxSize:100, options:[10,100] }) }))
const send = vi.mocked(request as (url:string,options?:Row) => Promise<unknown>)
const global = { stubs:{ PageDialog:{ props:['modelValue'],template:'<div class="dialog" v-if="modelValue"><slot/><slot name="footer"/></div>' },
  RouterLink:RouterLinkStub, ListPagination:true,TableRightToolbar:true } }
const page = (...items:Row[]) => ({ items,total:items.length,pageSize:10,page:1 })
const button = (view:VueWrapper,key:string) => view.findAll('button').find(item => actionName(item) === t(key))!
async function click(view:VueWrapper,key:string) {
  await button(view,key).trigger('click')
  await flushPromises()
}
const item = (id:string,menuType:Menu['menuType'],children:Menu[]=[]):Menu => ({
  id, title:'Menu '+id, code:'M'+id, permissionCode:'test.'+id, superAdminOnly:false, menuType, children, visible:true,sortNo:0,
})
const group = item('1','GROUP',[item('2','ROUTE',[item('3','BUTTON'),item('4','BUTTON')])])
const role = { id:'88', name:'Sales', code:'SALES', menuIds:['1','2','3'], dataScope:4, sortNo:0, status:1, version:7 }
function identity(permissions:string[],isSystem=false,accountType=777) {
  useSessionStore().current = { userId:'1',tenantId:isSystem?'0':'22',isSuperAdmin:isSystem,tenant:{id:isSystem?'0':'22'}, accountType,permissions } as Identity
}
enableAutoUnmount(afterEach)
beforeEach(() => {
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  setActivePinia(createPinia())
  useSessionStore().dicts.menu_type = [{value:'EXTERNAL',label:'Website'},{value:'REPORT',label:'Report'}]
  useSessionStore().dicts.menu_open_mode = [{value:'EMBED',label:'In workspace'}]
  useSessionStore().dicts.yes_no = [{label:'Yes',value:'1'},{label:'No',value:'2'}]
  vi.stubGlobal('matchMedia',() => ({matches:false,addEventListener(){},removeEventListener(){}}))

  send.mockReset()
})
afterEach(() => { vi.unstubAllGlobals(); vi.restoreAllMocks(); MessagePlugin.closeAll() })

it.each([0, '0', null, undefined, ''])('shows a dash for missing primary position %s in account details', async posId => {
  identity(['user.view'])
  send.mockResolvedValueOnce({id:'88',posId,posNames:['Analyst']})
  const view = mount(RecordDetails,{global,props:{id:'88',resource:'users'}})
  await flushPromises()
  const field = view.findAll('dt').find(node => node.text() === t('editor.primaryPosition'))!
  expect(field.element.nextElementSibling?.textContent?.trim()).toBe('—')
  expect(view.text()).toContain('Analyst')
})

it.each([false,true])('requires an explicit primary position before saving an account (editing=%s)', async editing => {
  identity(['user.manage'])
  const row = {id:'88',account:'alex',realName:'Alex',posId:'0',posIds:['9'],status:1,
    employeeStatus:'ACTIVE',employmentType:'FULL',version:2}
  send.mockImplementation(async url => url === '/positions/options' ? [{id:'8',name:'Architect'},{id:'9',name:'Analyst'}]
    : url === '/users/88' ? row : url === '/users' ? page() : [])
  const view = mount(RecordEditor,{global,props:{resource:'users',target:editing ? row : undefined}})
  await flushPromises()
  const select = (key:string) => view.findAllComponents(AdaptiveSelect).find(c => c.props('ariaLabel') === t(labelKey(key)))!
  const primary = select('posId')
  expect(primary.props('modelValue')).toBeUndefined()
  expect(primary.element.closest('.field-label')?.querySelector('b')?.textContent?.trim()).toBe('*')
  expect(view.text()).toContain(t('editor.positions'))
  if (!editing) {
    for (const key of ['account','realName'] as const) await view.get('input[aria-label="'+t(labelKey(key))+'"]').setValue(row[key])
    for (const dict of view.findAllComponents(SysDict)) {
      const value = {employee_status:'ACTIVE',employment_type:'FULL',common_status:1}[dict.props('code')]
      if (value) dict.vm.$emit('update:modelValue',value)
    }
  }
  const submit = async () => { await view.get('form').trigger('submit'); await flushPromises() }
  const required = t('form.required',{label:t('editor.primaryPosition')})
  await submit()
  expect(view.get('[role=alert]').text()).toContain(required)
  primary.vm.$emit('update:modelValue','8')
  await flushPromises()
  select('posIds').vm.$emit('update:modelValue',['9'])
  await submit()
  expect(primary.props('modelValue')).toBeUndefined()
  expect(view.get('[role=alert]').text()).toContain(required)
  expect(send.mock.calls.some(([,options]) => options?.method)).toBe(false)
  primary.vm.$emit('update:modelValue','8')
  await view.findAll('[role=tab]')[1].trigger('click')
  await flushPromises()
  expect(view.findAll('[role=tab]')[1].attributes('aria-selected')).toBe('true')
  await submit()
  expect(view.findAll('[role=tab]')[0].attributes('aria-selected')).toBe('true')
  expect(view.get('[role=alert]').text()).toContain(t('form.required',{label:t('common.sortOrder')}))
  const sort = view.getComponent(TInputNumber)
  expect(sort.props('modelValue') == null).toBe(true)
  expect(send).toHaveBeenCalledWith('/users', { query:expect.objectContaining({status:1}) })
  sort.vm.$emit('update:modelValue',0)
  await submit()
  expect(send).toHaveBeenCalledWith(editing ? '/users/88' : '/users',{
    method:editing ? 'PUT' : 'POST',body:expect.objectContaining({posId:'8',posIds:['8','9'],sortNo:0}),
  })
})

it('loads enabled managers and languages without selecting a default and sends all six user fields',async()=>{
  identity(['user.manage','user.view'],false,888)
  send.mockImplementation(async path=>path==='/users/options'?[{id:'91',name:'Manager',account:'lead'}]
    :path==='/languages/active'?[{code:'fr-FR',name:'Français',isDefault:true}]:[])
  const view=mount(RecordEditor,{global,props:{resource:'users'}})
  await flushPromises()
  const field=(key:string)=>view.get('[data-field="'+key+'"]')
  const manager=field('managerUserId').getComponent(AdaptiveSelect)
  const language=field('languageCode').getComponent(AdaptiveSelect)
  const date=view.getComponent(TDatePicker)
  for (const control of [manager.props(),language.props(),date.props()]) {
    expect([undefined,null,'']).toContain(control.modelValue)
    expect(control.clearable).toBe(true)
  }
  expect(manager.props('filterable')).toBe(true)
  expect(date.props('valueType')).toBe('YYYY-MM-DD')
  expect(field('jobNum').getComponent(TInput).props('maxlength')).toBe(32)
  expect(field('remark').getComponent(TTextarea).props('maxlength')).toBe(500)
  expect(field('sortNo').get('b').text()).toBe('*')
  expect(send).toHaveBeenCalledWith('/languages/active',expect.objectContaining({query:expect.objectContaining({tenantId:'22'})}))
  expect(selectOptions(language).map(o => o.value)).toEqual(['fr-FR'])
  for(const [key,value] of Object.entries({account:'sample',realName:'Test',jobNum:'E-101'})) await field(key).get('input').setValue(value)
  await field('remark').get('textarea').setValue('New account')
  date.vm.$emit('update:modelValue','2026-12-22')
  manager.vm.$emit('update:modelValue','91')
  language.vm.$emit('update:modelValue','fr-FR')
  field('sortNo').getComponent(TInputNumber).vm.$emit('update:modelValue',3)
  field('posId').getComponent(AdaptiveSelect).vm.$emit('update:modelValue','7')
  for(const [key,value] of Object.entries({employeeStatus:'ACTIVE',employmentType:'FULL',status:1})) {
    field(key).getComponent(SysDict).vm.$emit('update:modelValue',value)
  }
  expect(field('isAdmin').findComponent(TSwitch).exists()).toBe(true)
  send.mockRejectedValueOnce(new ApiError(400,{code:'ROLE_DISABLED'}))
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenLastCalledWith('/users',{method:'POST',body:expect.objectContaining({
    jobNum:'E-101',managerUserId:'91',languageCode:'fr-FR',joinDate:'2026-12-22',remark:'New account',sortNo:3,
  })})
  expect(view.findAll('[role=tab]')[1].attributes('aria-selected')).toBe('true')
  expect(field('roleIds').get('[role=alert]').text()).toBe(t('error.ROLE_DISABLED'))
})

it('excludes self, retains the saved user fields and submits explicit clears',async()=>{
  identity(['user.manage','user.view'])
  const row={id:'88',account:'alex',realName:'Alex',posId:'8',status:1,employeeStatus:'ACTIVE',employmentType:'FULL',
    version:4,sortNo:0,managerUserId:'91',managerName:'Lead',languageCode:'fr-FR',jobNum:'J12',joinDate:'2025-06-18',remark:'Test'}
  send.mockImplementation(async path=>path==='/users/88'?row:path==='/users/options'?[{id:'88',name:'Alex'},{id:'91',name:'Lead'}]:
    path==='/languages/active'?[{code:'fr-FR',name:'Français'}]:[])
  const view=mount(RecordEditor,{global,props:{resource:'users',target:row}})
  await flushPromises()
  const field=(key:string)=>view.get('[data-field="'+key+'"]')
  const manager=field('managerUserId').getComponent(AdaptiveSelect)
  expect(selectOptions(manager).map(o => o.value)).toEqual(['91'])
  expect(manager.props('modelValue')).toBe('91')
  expect(view.getComponent(TDatePicker).props('modelValue')).toBe(row.joinDate)
  expect(field('languageCode').getComponent(AdaptiveSelect).props('modelValue')).toBe('fr-FR')
  await field('jobNum').get('input').setValue('')
  await field('remark').get('textarea').setValue('')
  manager.vm.$emit('update:modelValue',undefined)
  field('languageCode').getComponent(AdaptiveSelect).vm.$emit('update:modelValue',undefined)
  view.getComponent(TDatePicker).vm.$emit('update:modelValue',null)
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenLastCalledWith('/users/88',{method:'PUT',body:expect.objectContaining({
    jobNum:null,managerUserId:null,languageCode:null,joinDate:null,remark:null,sortNo:0,version:4,
  })})
})

it('shows account metadata with a manager name, and dashes for missing values',async()=>{
  identity(['user.view'])
  for(const full of [true,false]){
    send.mockResolvedValueOnce(full ? {id:'88',jobNum:'E-101',managerUserId:'91',managerName:'Lead',languageCode:'en-US',
      joinDate:'2026-12-22',remark:'Account memo',sortNo:3}:{id:'88',managerUserId:'0',orgId:'0'})
    const view=mount(RecordDetails,{global,props:{id:'88',resource:'users'}})
    await flushPromises()
    for(const [key,value] of Object.entries({jobNum:'E-101',managerUserId:'Lead',languageCode:'English',joinDate:'2026-12-22',remark:'Account memo',sortNo:'3'})){
      const field=view.findAll('dt').find(node=>node.text()===t(labelKey(key)))!
      expect(field.element.nextElementSibling?.textContent?.trim()).toBe(full?value:'—')
    }
    view.unmount()
  }
})

it('preserves an inaccessible department leader without showing their identifier',async()=>{
  identity(['dept.manage'])
  const row={id:'88',parentId:'0',name:'Team',code:'TEAM',orgType:'101',leaderUserId:'8912345678901234',status:1,sortNo:1,version:2}
  send.mockImplementation(async url=>url==='/orgs/88'?row:[])
  const view=mount(RecordEditor,{global,props:{resource:'orgs',target:row}})
  await flushPromises()
  const leader=view.findAllComponents(AdaptiveSelect).find(item=>item.props('modelValue')===row.leaderUserId)!
  expect(selectOptions(leader)[0].label).toBe('—')
  expect(view.text()).not.toContain(row.leaderUserId)
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenCalledWith('/orgs/88',expect.objectContaining({method:'PUT',body:expect.objectContaining({leaderUserId:row.leaderUserId})}))
})
it('never substitutes unresolved position or organization IDs in directory detail',async()=>{
  identity(['role.view','user.view'])
  const missing='8912345678901234'
  send.mockImplementation(async url=>url==='/orgs/tree'||url.endsWith('/grantable-menus')?[]:
    url==='/users/88'?{id:'88',posId:missing,posIds:[missing],extraOrgIds:[missing]}:
    {...role,dataScope:5,customOrgIds:[missing],permissionScopes:[{permissionCode:'test.3',dataScope:5,customOrgIds:[missing]}]})
  for(const resource of ['users','roles'] as const){
    const view=mount(RecordDetails,{global,props:{id:'88',resource}})
    await flushPromises()
    expect(view.text()).not.toContain(missing)
    expect(view.text()).toContain('—')
    view.unmount()
  }
})
it('shows readable role and organization assignments in record details',async()=>{
  identity(['role.view','user.view'])
  const orgId='8912345678901234'
  send.mockImplementation(async url=>url==='/orgs/tree'?[{id:'2',name:'Company',children:[{id:orgId,name:'Research'}]}]:
    url.endsWith('/grantable-menus')?[group]:url==='/users/88'?{id:'88',roleIds:[orgId],roleNames:['Reviewer'],posId:'8',posName:'Architect'}:
    {...role,dataScope:5,customOrgIds:[orgId],permissionScopes:[{permissionCode:'test.3',dataScope:5,customOrgIds:[orgId]}]})
  for (const resource of ['users','roles'] as const) {
    const view=mount(RecordDetails,{global,props:{id:'88',resource}})
    await flushPromises()
    expect(view.text()).not.toContain(orgId)
    expect(view.text()).toContain(resource==='users'?'Reviewer':'Research')
    if (resource==='users') expect(view.text()).toContain('Architect')
    if(resource==='roles') {
      expect(view.findAll('.inline-actions strong').map(node=>node.text())).toContain('Menu 3')
      expect(view.text().split('Research')).toHaveLength(3)
      expect(view.get('.inline-actions').text()).not.toContain('test.3')
    }
  }
})
it.each([['users','user.manage'],['roles','role.manage'],['orgs','dept.manage'],['positions','position.manage'],['tenant-packages','system.packages.manage'],['tenants','system.tenants.manage']] as const)('confirms %s status updates with the current version',async(resource,permission)=>{
  identity([permission],true)
  for (const status of [1,2]) {
    const row={...role,accountType:777,realName:'Walker',parentId:'2',status}
    send.mockImplementation(async url=>url==='/orgs/tree'?[row]:url.endsWith('/options')?[]:page(row))
    const view=mount(DirectoryPage,{global,props:{resource}})
    await flushPromises()
    const label=t(status===1?'common.disable':'common.enable')
    await view.get('.row-status-switch').trigger('click')
    await flushPromises()
    const prompt=vi.mocked(dialogs.confirmAction).mock.calls.at(-1)?.[0]
    expect(prompt).toContain(label)
    expect(String(prompt).includes(t('wave.positionHint'))).toBe(status===1 && resource==='positions')
    expect(send).toHaveBeenCalledWith('/'+resource+'/88/status',{method:'PUT',body:{version:7,status:status===1?2:1}})
    view.unmount()
  }
})
it.each([
  ['users','user.manage',{id:'1', accountType:777}],
  ['users','user.manage',{id:'2', accountType:777, isAdmin:true}],
  ['orgs','dept.manage',{id:'3',parentId:'0'}],
  ['menus','menus.manage',{id:'5',builtIn:true,parentId:'0',menuType:'GROUP'}],
] as const)('locks protected %s rows before confirmation',async (resource,permission,fields)=>{
  identity([permission],true)
  const row = { ...role, ...fields }
  send.mockImplementation(async url => url === '/orgs/tree' ? [row] : page(row))
  const view = mount(DirectoryPage,{global,props:{resource}})
  await flushPromises()
  const control = view.get('.row-status-switch')
  expect(control.classes()).toContain('t-is-disabled')
  await control.trigger('click')
  expect(dialogs.confirmAction).not.toHaveBeenCalled()
  expect(send.mock.calls.some(([,o]) => o?.method === 'PUT')).toBe(false)
})
it('switches only a writable dictionary item, keeping its type and raw label',async()=>{
  identity(['dict.manage'])
  const dictionary = {id:'51',isTenant:'Y',code:'order_state'}
  const row = {id:'91',ownerScope:'TENANT',label:'Raw',dictTypeId:'51',value:'open',status:1,version:9}
  const reload = vi.spyOn(useSessionStore(),'reloadDictionaries').mockResolvedValue(undefined)
  send.mockImplementation(async url => url === '/dict-items/91' ? row : page(
    {...row,label:'Translation'}, {...row,id:'92',ownerScope:'SYSTEM',source:'ENUM'}))
  const view = mount(DirectoryPage,{global,props:{resource:'dict-items',dictionary}})
  await flushPromises()
  expect(view.findAll('.row-status-switch')).toHaveLength(1)
  await view.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(send).toHaveBeenCalledWith('/dict-items/91',{method:'PUT',body:expect.objectContaining({
    dictTypeId:'51',label:'Raw',status:2,version:9,
  })})
  expect(reload).toHaveBeenCalledOnce()
})
it('uses matching small light tags for super-admin restrictions and both dictionary flags, preserving missing values',async()=>{
  identity(['menus.manage','dict.manage'],true)
  send.mockResolvedValueOnce(page(item('1','GROUP'),{...item('2','GROUP'), superAdminOnly:true}))
  const menus = mount(DirectoryPage,{global,props:{resource:'menus'}})
  await flushPromises()
  const flags = (view:VueWrapper) => view.findAll('tbody .boolean-tag.t-tag--light-outline:not(.t-size-s)').map(tag=>[
    tag.classes().find(c=>['t-tag--primary','t-tag--warning','t-tag--default'].includes(c)),tag.text(),
  ])
  const no = ['t-tag--default',t('common.no')]
  const warning = ['t-tag--warning',t('common.yes')]
  expect(flags(menus)).toEqual([no,warning])
  send.mockResolvedValueOnce(page(
    {id:'1',name:'Type A',sysFlag:'Y',isTenant:'N'},
    {id:'2',name:'Type B',sysFlag:'N',isTenant:'Y'},
    {id:'3',name:'Type C',sysFlag:null,isTenant:''},
  ))
  const types = mount(DirectoryPage,{global,props:{resource:'dict-types'}})
  await flushPromises()
  expect(flags(types)).toEqual([warning,no,no,['t-tag--primary',t('common.yes')]])
  expect(types.findAll('tbody tr').at(-1)!.findAll('td').slice(2,4).map(td=>td.text())).toEqual(['—','—'])
})
it('requests global menus with both super-admin filter values and clears the filter',async()=>{
  identity(['menus.manage'],true)
  send.mockResolvedValue(page(item('1','GROUP')))
  const view = mount(DirectoryPage,{global,props:{resource:'menus'}})
  await flushPromises()
  const control = view.findAllComponents(AdaptiveSelect).find(c=>c.props('ariaLabel')===t('menus.superAdminOnly'))!
  for (const value of ['true','false',undefined]) {
    control.vm.$emit('update:modelValue',value)
    view.getComponent({name:'FilterToolbar'}).vm.$emit('search')
    await flushPromises()
    const last = send.mock.calls.filter(([url])=>url==='/menus').at(-1)!
    expect(last[1]?.query.superAdminOnly).toBe(value)
  }
  expect(send.mock.calls.filter(([url])=>url==='/menus')).toHaveLength(4)
})
it('retains a renamed built-in menu title in the tenant list and after refreshing permissions',async()=>{
  identity(['menus.manage'],true)
  const row = {...item('5','ROUTE'),title:'Studio Journal',titleKey:'monitor.audit',builtIn:true,
    code:'audit-logs',parentId:'0',status:1,version:4,keepAlive:true,affixTab:false,routePath:'/audit-logs'}
  send.mockResolvedValue(page(row))
  const view = mount(DirectoryPage,{global,props:{resource:'menus'}})
  await flushPromises()
  expect(view.get('tbody').text()).toContain(row.title)
  send.mockResolvedValueOnce(page({...row,version:5},item('6','GROUP')))
  view.getComponent({name:'TableRightToolbar'}).vm.$emit('refresh')
  await flushPromises()
  expect(send.mock.calls.filter(([path])=>path==='/menus')).toHaveLength(2)
  expect(view.get('tbody').text()).toContain(row.title)
})
it('uses original menu fields and keeps both tab flags and the displayed version when switching',async()=>{
  identity(['menus.manage'],true)
  const row = {...item('5','ROUTE'),parentId:'0',status:1,version:4,keepAlive:true,affixTab:false,routePath:'/orders'}
  const refresh = vi.spyOn(useSessionStore(),'refresh').mockResolvedValue(null)
  send.mockImplementation(async url => url === '/menus/5' ? row : page({...row,title:'Translation'}))
  const view = mount(DirectoryPage,{global,props:{resource:'menus'}})
  await flushPromises()
  await view.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(send).toHaveBeenCalledWith('/menus/5',{method:'PUT',body:expect.objectContaining({
    title:row.title,keepAlive:true,affixTab:false,version:4,status:2,routePath:'/orders',
  })})
  expect(refresh).toHaveBeenCalledOnce()
})
it.each([true,false])('requires both the super administrator identity and menu permission (%s)',platform=>{
  identity([],platform,888)
  expect(useSessionStore().allowed('menus.manage')).toBe(false)
  identity(['menus.manage'],platform)
  expect(useSessionStore().allowed('menus.manage')).toBe(platform)
})

it('uses a required boolean for super administrator menus and validates destinations',async ()=>{
  identity(['menus.manage','report.view'],true)
  send.mockImplementation(async path=>path==='/reports'?page({id:'13',name:'Orders'}):page())
  const editor=mount(RecordEditor,{global,props:{resource:'menus'}})
  await flushPromises()
  const select=(value:string)=>editor.findAllComponents(AdaptiveSelect).find(s=>s.props('modelValue')===value)!
  const field=(key:string)=>editor.findAllComponents(AdaptiveSelect).find(s=>s.props('ariaLabel')===t(labelKey(key)))!
  const only=editor.getComponent(TSwitch)
  expect(only.props('disabled')).toBe(false)
  expect(only.props('modelValue')).toBeUndefined()
  expect(editor.text()).toContain(t('menus.superAdminOnly'))
  expect(selectOptions(field('menuType')).map(o => o.label)).toEqual(['Website','Report'])
  field('menuType').vm.$emit('update:modelValue','EXTERNAL')
  await flushPromises()
  expect(field('openMode').props('modelValue')).toBeUndefined()
  expect(selectOptions(field('openMode')).map(o => o.label)).toEqual(['In workspace'])
  select('EXTERNAL').vm.$emit('update:modelValue','REPORT')
  await flushPromises()
  expect(editor.text()).toContain(t('menus.report'))
  const fields={superAdminOnly:false,url:'https://example.com',openMode:'EMBED',reportId:'13',routePath:'/stale'}
  const external=payload('menus',{...fields,menuType:'EXTERNAL'})
  expect(external).toMatchObject({url:fields.url,openMode:'EMBED',superAdminOnly:false})
  expect(external).not.toHaveProperty('reportId')
  const report=payload('menus',{...fields,menuType:'REPORT'})
  expect(report).toMatchObject({reportId:'13'})
  expect(report).not.toHaveProperty('routePath')
  expect(report).not.toHaveProperty('url')
})
it('keeps protected menu deletion disabled and moves translation from the list to the editor',async ()=>{
  identity(['menus.manage','languages.manage'],true)
  const row = { ...group, children:[], builtIn:true }
  send.mockImplementation(async path=>path==='/menus' ? page(row) : page())
  const view=mount(DirectoryPage,{global,props:{resource:'menus'}})
  await flushPromises()
  const permission = tableColumn(view, 'permissionCode')
  expect(Number(permission.minWidth)).toBeGreaterThanOrEqual(210)
  expect(view.findAll('tbody button.table-action')).toHaveLength(3)
  expect((await moreItem(view,t('common.delete'))).props('disabled')).toBe(true)
  expect(view.findAll('button').map(actionName)).not.toContain(t('localization.content'))
  expect(view.find('.language-trigger').exists()).toBe(false)
  expect(send).not.toHaveBeenCalledWith('/lang-texts',expect.anything())
})

it('assembles paged menus into a tree and inherits the selected route parent and its super administrator restriction',async () => {
  identity(['menus.manage'],true)
  const root = { ...group,superAdminOnly:true,children:[],parentId:'0',status:1 }
  const child = { ...item('2','ROUTE'),superAdminOnly:true,parentId:'1',status:1 }
  send.mockImplementation(async (_,options) => ({ ...page(options?.query.page === 1 ? root : child),total:2 }))
  const view = mount(DirectoryPage,{global,props:{resource:'menus'}})
  await flushPromises()
  expect(send).toHaveBeenCalledTimes(2)
  expect(view.text()).not.toContain(child.title)
  await click(view,'facet.expand')
  expect(view.text()).toContain(child.title)
  const buttons = view.findAll('tbody tr button').filter(b => actionName(b) === t('menus.addChild'))
  await buttons[1].trigger('click')
  await flushPromises()
  expect(view.getComponent(RecordEditor).findAllComponents(AdaptiveSelect).map(s => s.props('modelValue'))).toEqual(expect.arrayContaining(['2',undefined]))
  expect(view.getComponent(RecordEditor).getComponent(TSwitch).props()).toMatchObject({ modelValue:true,disabled:true })
})

it('requires an explicit sort order and accepts zero for new positions',async()=>{
  identity(['position.manage'])
  useSessionStore().dicts.common_status=[{value:'1',label:'Enabled',isDefault:true}]
  send.mockResolvedValue({id:'8'})
  const view=mount(RecordEditor,{global,props:{resource:'positions'}})
  await flushPromises()
  await view.get('input[aria-label="'+t('common.name')+'"]').setValue('Architect')
  await view.get('input[aria-label="'+t('common.code')+'"]').setValue('architect')
  const order=view.getComponent(TInputNumber)
  expect(order.props('modelValue')).toBeUndefined()
  await view.get('form').trigger('submit')
  expect(view.text()).toContain(t('form.required',{label:t('common.sortOrder')}))
  expect(send).not.toHaveBeenCalled()
  order.vm.$emit('update:modelValue',0)
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenCalledWith('/positions',{method:'POST',body:expect.objectContaining({sortNo:0,status:1})})
})

it('offers the registered icons and leaves new menus without a status without overwriting an existing status', async () => {
  identity(['menus.manage'],true)
  const row = { ...item('22','GROUP'), icon:'LegacyLogo',status:2 }
  send.mockImplementation(async path => path==='/menus/22' ? row : page())
  const editor = mount(RecordEditor,{global,props:{resource:'menus'}})
  await flushPromises()
  const picker = editor.getComponent(MenuIconPicker)
  const select = picker.getComponent(AdaptiveSelect)
  expect(select.props()).toMatchObject({filterable:true,clearable:true})
  expect(editor.findAllComponents(AdaptiveSelect).map(s=>s.props('modelValue'))).not.toContain(1)
  expect(selectOptions(picker).map(opt => opt.value)).toEqual([...iconNames,...Object.keys(providerIcons),...customIcons.keys()])
  select.vm.$emit('update:modelValue','Folder')
  await flushPromises()
  expect(picker.props('modelValue')).toBe('Folder')
  select.vm.$emit('update:modelValue',null)
  await flushPromises()
  expect(picker.props('modelValue')).toBeNull()
  const edit = mount(RecordEditor,{global,props:{resource:'menus',target:row}})
  await flushPromises()
  expect(edit.findAllComponents(AdaptiveSelect).map(s=>s.props('modelValue'))).toEqual(expect.arrayContaining(['LegacyLogo',2]))
})

it('does not let a filtered department root issue a delete, but permits an ordinary child', async () => {
  identity(['dept.manage'])
  const root = {id:'7',parentId:'0',name:'LuXiu 平台',children:[{id:'8',parentId:'7',name:'Leaf'}]}
  send.mockImplementation(async url => url === '/orgs/tree' ? [root] : true)
  const view = mount(DirectoryPage,{global,props:{resource:'orgs'}})
  await flushPromises()
  expect(tableColumn(view, 'name')).toMatchObject({width:360,ellipsis:false})
  expect(view.get('.tree-title[data-kind="ORG"] .tree-name').text()).toBe(root.name)
  expect(view.text()).toContain(t('departments.rootProtected'))
  expect((await moreItem(view,t('common.delete'))).props('disabled')).toBe(true)
  await view.get('form input').setValue('Leaf')
  await view.get('form').trigger('submit')
  expect((await moreItem(view,t('common.delete'))).props('disabled')).toBe(true)
  await (await moreItem(view,t('common.delete'),1)).trigger('click')
  await flushPromises()
  expect(send).toHaveBeenCalledWith('/orgs/8',{method:'DELETE'})
  expect(send).not.toHaveBeenCalledWith('/orgs/7',expect.anything())
})

it('allows native column dragging on the two-pane grant tree only, without changing selected actions', async () => {
  const view = mount(MenuChoices, { props:{ menus:[group], modelValue:['1','2','3'] }, attachTo:document.body })
  const root = view.get<HTMLElement>('.menu-choices').element
  const content = view.get<HTMLElement>('.t-table__content').element
  const setWidth = async (width:number) => {
    root.getBoundingClientRect = content.getBoundingClientRect = () => new DOMRect(0,0,width,300)
    window.dispatchEvent(new Event('resize'))
    await flushPromises()
    expect(view.get('.t-table').classes().includes('t-table--column-resizable')).toBe(width > 640)
  }
  await click(view,'facet.expand')
  await setWidth(900)
  const [navigation, buttons] = view.findAll<HTMLElement>('thead th')
  navigation.element.getBoundingClientRect = () => new DOMRect(0,0,300,40)
  buttons.element.getBoundingClientRect = () => new DOMRect(300,0,600,40)
  await navigation.trigger('mousemove',{clientX:299})
  expect(navigation.element.style.cursor).toBe('col-resize')
  await navigation.trigger('mousedown',{clientX:299})
  document.dispatchEvent(new MouseEvent('mousemove',{clientX:359}))
  document.dispatchEvent(new MouseEvent('mouseup',{clientX:359}))
  await flushPromises()
  expect(view.get<HTMLElement>('colgroup col').element.style.width).toBe('360px')
  // 从同一分界线的另一侧拖动，按钮区仍须占用剩余宽度，不能把外层授权弹窗撑宽。
  navigation.element.getBoundingClientRect = () => new DOMRect(0,0,360,40)
  buttons.element.getBoundingClientRect = () => new DOMRect(360,0,540,40)
  await buttons.trigger('mousemove',{clientX:361})
  buttons.element.setAttribute('draggable','false')
  await buttons.trigger('mousedown',{clientX:361})
  document.dispatchEvent(new MouseEvent('mousemove',{clientX:401}))
  document.dispatchEvent(new MouseEvent('mouseup',{clientX:401}))
  await flushPromises()
  // 等待 TDesign 在按下后移除表头拖放属性，再切换容器模式。
  await vi.waitFor(()=>expect(buttons.attributes('draggable')).toBeUndefined())
  const [first,last] = view.findAll<HTMLElement>('colgroup col').map(col=>col.element.style.width)
  expect(first).toBe('400px')
  expect(last).toBe('')
  await setWidth(640)
  await setWidth(390)
  await setWidth(880)
  expect(view.get<HTMLElement>('colgroup col').element.style.width).toBe('33%')
  expect(view.get('[data-menu-id="3"]').classes()).toContain('t-is-checked')
  expect(view.emitted('update:modelValue')).toBeUndefined()
})

it('applies and removes the workspace stripe on the menu grant tree without losing selected actions', async () => {
  const stripe = ref(false)
  const view = mount(MenuChoices, {props:{ menus:[group], modelValue:['1','2','3'] },
    global:{provide:{ [tableStripeKey]:stripe }},
  })
  await flushPromises()
  await click(view,'facet.expand')
  for (const active of [false,true,false]) {
    stripe.value = active
    await flushPromises()
    expect(view.get('.t-table').classes().includes('t-table--striped')).toBe(active)
    expect(view.get('[data-menu-id="3"]').classes()).toContain('t-is-checked')
  }
  expect(view.emitted('update:modelValue')).toBeUndefined()
})

it('marks mixed groups, selects ancestors, and clears hidden actions when their page is removed', async () => {
  const view = mount(MenuChoices,{props:{menus:[group],modelValue:[] as string[],
    'onUpdate:modelValue':(ids:string[])=>view.setProps({modelValue:ids})}})
  await flushPromises()
  const check = (id:string) => view.get('[data-menu-id="'+id+'"] input')
  await click(view,'facet.expand')
  await check('3').setValue(true)
  await flushPromises()
  expect(new Set(view.props('modelValue'))).toEqual(new Set(['1','2','3']))
  expect(view.find('[data-menu-id="1"].t-is-indeterminate').exists()).toBe(true)
  await check('1').setValue(true)
  await flushPromises()
  expect(view.props('modelValue')).toContain('4')
  await view.get('input[type="text"]').setValue('test.3')
  expect(view.find('[data-menu-id="4"]').exists()).toBe(false)
  await check('2').setValue(false)
  await flushPromises()
  expect(view.props('modelValue')).toEqual([])
})

it.each(['zh-CN','en-US'])('shows matching text-only menu tags in the directory and permission matrix in %s',async language=>{
  const previous = localeState.code
  localeState.code = language
  try {
    identity(['menus.manage'],true)
    const fetch = vi.fn()
    vi.stubGlobal('fetch',fetch)
    const nodes = [item('1','GROUP'),item('2','ROUTE'),item('3','BUTTON'),item('4','REPORT'),item('5','EXTERNAL')]
    send.mockResolvedValueOnce(page(...nodes.map((row,i)=>({...row,parentId:['0','1','2','1','1'][i]}))))
    const list = mount(DirectoryPage,{global,props:{resource:'menus'}})
    await flushPromises()
    await click(list,'facet.expand')
    for (const [key,min] of Object.entries({status:96,menuType:96,superAdminOnly:96})) {
      expect(Number(tableColumn(list,key).width)).toBeGreaterThanOrEqual(min)
    }
    const matrix = mount(MenuChoices,{props:{menus:[{...nodes[0],children:[
      {...nodes[1],children:[nodes[2]]},nodes[3],nodes[4],
    ]}],modelValue:[]}})
    await flushPromises()
    for(const node of nodes){
      for(const view of [list,matrix]){
        const badge = view.findAllComponents(MenuTypeBadge).find(b=>b.props('type')===node.menuType)!
        expect(badge.classes()).toContain('t-tag--light-outline')
        expect(badge.classes()).not.toContain('t-size-s')
        expect(badge.find('svg').exists()).toBe(false)
        expect(badge.text()).toBe(t('space.'+node.menuType))
      }
    }
    expect(matrix.get('thead th').text()).toBe(t('permissions.navigation'))
    expect(matrix.get('thead [data-type=BUTTON]').text()).toBe(t('space.BUTTON'))
    expect(matrix.get('.action-cell [data-menu-id="3"] [data-type=BUTTON]').text()).toBe(t('space.BUTTON'))
    expect(matrix.findAll('.access-only').map(n=>n.text())).toEqual([t('permissions.noButtons'),t('permissions.noButtons')])
    expect(matrix.findAll('.row-batch')).toHaveLength(1)
    expect(fetch).not.toHaveBeenCalled()
  } finally { localeState.code = previous }
})

it('selects and clears just the buttons on a page, without revoking access or changing other pages',async()=>{
  const menus = [item('1','GROUP',[...group.children!,item('5','ROUTE',[item('6','BUTTON')])])]
  const view = mount(MenuChoices,{props:{menus,modelValue:['1','5','6','999'],
    'onUpdate:modelValue':(ids:string[])=>view.setProps({modelValue:ids})}})
  await flushPromises()
  const batch = () => view.findAll('.row-batch')[0]
  expect(batch().text()).toBe(t('permissions.selectButtons'))
  await batch().trigger('click')
  await flushPromises()
  expect(view.emitted('update:modelValue')).toHaveLength(1)
  expect(new Set(view.props('modelValue'))).toEqual(new Set(['1','2','3','4','5','6','999']))
  expect(view.findAll('.action-pill.t-is-checked .menu-type-badge.t-tag--success.t-tag--light-outline')).toHaveLength(3)
  expect(batch().text()).toBe(t('permissions.clearButtons'))
  await batch().trigger('click')
  await flushPromises()
  expect(new Set(view.props('modelValue'))).toEqual(new Set(['1','2','5','6','999']))
  expect(view.get<HTMLInputElement>('[data-menu-id="2"] input').element.checked).toBe(true)
  expect(view.get('[role=alert]').text()).toBe(t('roles.unavailable') + ' · 1')
  expect(view.get('[aria-live=polite]').text()).toBe(t('platform.selected',{count:5}))
})

it('keeps nested page grants independent when selecting a branch or clearing a collapsed one',async()=>{
  const nested = item('7','GROUP',[item('8','ROUTE',[item('9','BUTTON')])])
  const menus = [item('1','GROUP',[...group.children!,nested])]
  const view = mount(MenuChoices,{props:{menus,modelValue:['1','2'],
    'onUpdate:modelValue':(ids:string[])=>view.setProps({modelValue:ids})}})
  await flushPromises()
  const check = (id:string) => view.get<HTMLInputElement>('[data-menu-id="'+id+'"] input')
  expect(view.find('[data-menu-id="8"]').exists()).toBe(false)
  await check('7').setValue(true)
  await flushPromises()
  expect(new Set(view.props('modelValue'))).toEqual(new Set(['1','2','7','8','9']))
  await click(view,'facet.expand')
  expect(check('9').element.checked).toBe(true)
  expect(check('3').element.checked).toBe(false)
  await view.findAll('button.branch')[1].trigger('click')
  await check('7').setValue(false)
  await flushPromises()
  expect(new Set(view.props('modelValue'))).toEqual(new Set(['1','2']))
  await check('2').setValue(false)
  await flushPromises()
  expect(view.props('modelValue')).toEqual([])
})

it('hides codes without changing search, keeps admin labels, and scopes batch actions to visible matches',async()=>{
  const admin = {...item('3','BUTTON'),superAdminOnly:true,permissionCode:''}
  const menus = [item('1','GROUP',[item('2','ROUTE',[admin,item('4','BUTTON')])])]
  const view = mount(MenuChoices,{props:{menus,modelValue:[] as string[],
    'onUpdate:modelValue':(ids:string[])=>view.setProps({modelValue:ids})}})
  await flushPromises()
  expect(view.get('[data-menu-id="3"] code').text()).toBe('M3')
  expect(view.get('[data-menu-id="4"] code').text()).toBe('test.4')
  expect(view.getComponent(TSwitch).props('modelValue')).toBe(true)
  await view.get('.t-switch').trigger('click')
  expect(view.find('code').exists()).toBe(false)
  expect(view.emitted('update:modelValue')).toBeUndefined()
  await view.get('input[type=text]').setValue('m3')
  await flushPromises()
  expect(view.get('[data-menu-id="3"]').text()).toContain(t('menus.superAdminOnly'))
  expect(view.get<HTMLInputElement>('[data-menu-id="1"] input').element.disabled).toBe(true)
  expect(view.find('[data-menu-id="4"]').exists()).toBe(false)
  await view.get('.row-batch').trigger('click')
  await flushPromises()
  expect(new Set(view.props('modelValue'))).toEqual(new Set(['1','2','3']))
  await view.get('input[type=text]').setValue('test.4')
  await flushPromises()
  await view.get('.row-batch').trigger('click')
  await flushPromises()
  expect(new Set(view.props('modelValue'))).toEqual(new Set(['1','2','3','4']))
  await view.get('.row-batch').trigger('click')
  await flushPromises()
  expect(new Set(view.props('modelValue'))).toEqual(new Set(['1','2','3']))
})

it('keeps read-only matrix navigation and code visibility usable without allowing grants',async()=>{
  const view = mount(MenuChoices,{props:{menus:[group],modelValue:['1','2','3'],disabled:true}})
  await flushPromises()
  const checks = view.findAll<HTMLInputElement>('.choices input[type=checkbox]')
  expect(checks).toHaveLength(4)
  expect(checks.every(control=>control.element.disabled)).toBe(true)
  expect(view.get<HTMLButtonElement>('.row-batch').element.disabled).toBe(true)
  await view.get('.row-batch').trigger('click')
  await click(view,'facet.collapse')
  expect(view.find('.action-pill').exists()).toBe(false)
  await view.get('input[type=text]').setValue('test.3')
  await flushPromises()
  expect(view.get('.action-pill').text()).toContain('test.3')
  await view.get('input[type=text]').setValue('')
  await flushPromises()
  expect(view.find('.action-pill').exists()).toBe(false)
  await click(view,'facet.expand')
  expect(view.findAll('.action-pill')).toHaveLength(2)
  await view.get('.t-switch').trigger('click')
  expect(view.find('code').exists()).toBe(false)
  expect(view.emitted('update:modelValue')).toBeUndefined()
})

it.each(['roles','tenant-packages','tenants'] as const)('opens %s details with view permission only and never renders connection strings',async resource => {
  identity([resource === 'roles' ? 'role.view' : resource === 'tenants' ? 'system.tenants.view' : 'system.packages.view'],resource !== 'roles')
  const row = { ...role,tenantType:2,hasConnection:true,connection:'should-not-render',menuIds:['1','2','3','999'] }
  send.mockImplementation(async url => url.endsWith('/grantable-menus') ? [group] : url.endsWith('/88') ? row : page(row))
  const view = mount(DirectoryPage,{global,props:{resource}})
  await flushPromises()
  await click(view,resource === 'roles' ? 'roles.permissions' : 'common.detail')
  const details = view.getComponent(RecordDetails)
  expect(details.text()).toContain('Sales')
  expect(details.text()).not.toContain('should-not-render')
  if (resource !== 'tenants') {
    expect(details.get('[role="alert"]').text()).toBe(t('roles.unavailable') + ' · 1')
    expect(details.get<HTMLInputElement>('[data-menu-id="3"] input').element.disabled).toBe(true)
  }
  expect(send.mock.calls.every(([path,o])=> !o?.method && path !== '/orgs/tree')).toBe(true)
})

it('previews changes before a single versioned PUT and retains draft on conflict until reload is confirmed',async () => {
  identity(['role.manage'])
  let written = false
  send.mockImplementation(async (url,o) => {
    if (url === '/orgs/tree') return []
    if (url === '/roles/grantable-menus') return [group]
    if (o?.method === 'PUT') { written = true; throw new ApiError(409,{code:'VERSION_CONFLICT'}) }
    return written ? { ...role,name:'Remote',version:8 } : role
  })
  const view = mount(RecordEditor,{global,props:{resource:'roles',target:role}})
  await flushPromises()
  const name = () => view.get<HTMLInputElement>('form input')
  await name().setValue('Local')
  await view.get('form').trigger('submit')
  expect(written).toBe(false)
  expect(view.get('.comparison').text()).toContain('Local')
  await click(view,'common.confirmSave')
  expect(send).toHaveBeenCalledWith('/roles/88',{method:'PUT',body:expect.objectContaining({version:7,name:'Local'})})
  expect(view.get('.comparison').text()).toContain('Remote')
  expect(view.get('.comparison').text()).toContain('Local')
  vi.mocked(dialogs.confirmAction).mockRejectedValueOnce('cancel')
  await click(view,'roles.reload')
  expect(name().element.value).toBe('Local')
  await click(view,'roles.reload')
  expect(name().element.value).toBe('Remote')
  expect(send.mock.calls.filter(([,o]) => o?.method === 'PUT')).toHaveLength(1)
})

it('only falls back to permitted, static destinations for temporary menu failures',async () => {
  identity(['role.view','ops.view'])
  const session = useSessionStore()
  send.mockRejectedValueOnce(new ApiError(502,{})).mockResolvedValueOnce([]).mockRejectedValueOnce(new ApiError(403,{}))
  await session.reloadMenus()
  expect(session.menuUnavailable).toBe(true)
  const paths = fallbackMenu(false,session.allowed).map(item => item.path)
  expect(paths).toContain('/roles')
  expect(paths).toContain('/ops-monitor')
  expect(paths).not.toContain('/users')
  expect(paths.every(path => !path?.includes(':'))).toBe(true)
  await session.reloadMenus()
  expect(session.menuUnavailable).toBe(false)
  expect(session.menus).toEqual([])
  await expect(session.reloadMenus()).rejects.toMatchObject({status:403})
  expect(session.menuUnavailable).toBe(false)
})

it('resolves only permitted enterprise external and report targets', () => {
  const external:Menu = {...item('20','EXTERNAL'),url:'https://example.org/a',openMode:'EMBED'}
  const report:Menu = {...item('21','REPORT'),reportId:'9007199254740997'}
  const permission = (code?:string) => code !== 'test.22'
  const nodes = contextMenu([external,report,{...external,id:'24',openMode:'NEW_WINDOW'},
    {...external,id:'25',url:'https://127.0.0.1/'},{...external,id:'26',url:'http://example.org/'},
    {...item('22','EXTERNAL'),url:external.url,openMode:'NEW_WINDOW'}],false,permission)
  expect(nodes).toHaveLength(3)
  expect(nodes[0]).toMatchObject({path:'/external/20',frameUrl:external.url})
  expect(nodes[1].path).toBe('/reports?reportId=9007199254740997')
  expect(nodes[2].newTabUrl).toBe(external.url)
  expect(contextMenu([external,report],true,permission)).toHaveLength(2)
  expect(contextMenu([report],false,code=>code!=='report.view')).toEqual([])
})

it.each(['/recover','/confirm-email'])('requires an explicit action and consumes %s once', async path=>{
  const router = createRouter({history:createMemoryHistory(),routes:[{path,component:EmailLinkPage},{path:'/login',component:EmailLinkPage}]})
  await router.push(path+'?token=example')
  const view = mount(EmailLinkPage,{global:{...global,plugins:[router]}})
  expect(send).not.toHaveBeenCalled()
  if (path === '/recover') {
    const [password, repeat] = view.findAll('input')
    await password.setValue('example-new')
    await repeat.setValue('not-matching')
    expect(view.find('[data-field=repeat] .field-error').exists()).toBe(true)
    await repeat.setValue('example-new')
    expect(view.find('.field-error').exists()).toBe(false)
  }
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenCalledWith('/auth'+path,{method:'POST',body:{token:'example',...(path==='/recover'?{newPassword:'example-new'}:{})}})
  expect(view.find('form').exists()).toBe(false)
  expect(send).toHaveBeenCalledOnce()
})

it.each([
  ['SELF',false,false],['ALL',false,true],['BOTH',true,true],
] as const)('respects employee session policy %s', async (policy,one,all)=>{
  identity(['user.sessions','user.view'])
  const store = useSessionStore()
  store.current = {...store.current!,sessionAdmin:policy}
  const view=mount(EmployeeActions,{global,props:{row:{id:'9',account:'staff',accountType:777}}})
  expect(view.text().includes(t('accounts.sessions'))).toBe(one)
  expect(view.text().includes(t('wave.endAll'))).toBe(all)
  send.mockResolvedValue([{sid:'terminal',loginAt:'2026-12-16T00:00:00Z'}])
  if (one) {
    await click(view,'accounts.sessions')
    await click(view,'operations.onlineUsers.end')
    expect(send).toHaveBeenCalledWith('/users/9/sessions/terminal',{method:'DELETE'})
  }
  if (all) {
    await click(view,'wave.endAll')
    expect(send).toHaveBeenCalledWith('/users/9/sessions',{method:'DELETE'})
  } else expect(send).not.toHaveBeenCalled()
})

it('lets a platform manager use the account and role screens with department and position lookups',async ()=>{
  identity(['user.manage','role.manage','role.view','user.view'],true)
  const store = useSessionStore()
  const paths = fallbackMenu(true,store.allowed).map(row=>row.path)
  expect(paths).toEqual(expect.arrayContaining(['/roles','/users']))
  expect(paths).not.toContain('/orgs')
  const orgName = '杭州澄海文化展览运营中心'
  send.mockImplementation(async path=>path==='/users'?page({id:'9',accountType:999,account:'root',realName:'Admin',orgName}):[])
  const view=mount(DirectoryPage,{global,props:{resource:'users'}})
  await flushPromises()
  expect(tableColumn(view,'orgName')).toMatchObject({width:212,ellipsis:false})
  expect(view.get('tbody').text()).toContain(orgName)
  expect(send.mock.calls.map(([path])=>path)).toEqual(expect.arrayContaining(['/users','/roles/options','/positions/options','/orgs/tree']))
  expect(button(view,'common.edit').element.disabled).toBe(true)
  for (const key of ['space.reset','common.delete']) {
    expect((await moreItem(view,t(key))).props('disabled')).toBe(true)
  }
  expect(view.text()).toContain(t('wave.transfer'))
})

it('bulk scope applies only to selected permission codes and clears previous custom orgs',async ()=>{
  identity(['role.manage'])
  const view = mount(PermissionScopes,{global,props:{menus:[group],ids:['2','3'],orgs:[],disabled:false,
    modelValue:[{permissionCode:'test.3',dataScope:5,customOrgIds:['10']}]}})
  expect(view.get('.scopes').text()).not.toMatch(/test\.[23]/)
  view.findAllComponents(SysDict)[0].vm.$emit('update:modelValue',3)
  await flushPromises()
  await click(view,'wave.apply')
  expect(view.emitted('update:modelValue')?.at(-1)?.[0]).toEqual(['test.2','test.3'].map(permissionCode=>({permissionCode,dataScope:3,customOrgIds:[]})))
})

it('sends logout scope explicitly when signing out on all devices',async ()=>{
  identity([])
  const store=useSessionStore()
  await store.logout('ALL')
  expect(send).toHaveBeenCalledWith('/auth/logout',{method:'POST',body:{mode:'ALL'}})
  expect(store.current).toBeNull()
})

it('uses only declared route alternatives for manage-only users',()=>{
  const row:Menu={...item('2','ROUTE'),permissionCode:'user.view',routePath:'/users'}
  expect(contextMenu([row,{...row,permissionCode:'custom.view'}],false,code=>!code || code==='user.manage').map(x=>x.path)).toEqual(['/users'])
})

it('separates identity changes from ordinary employee roles and includes the current version',async()=>{
  identity(['user.manage'],false,888)
  send.mockResolvedValue([{id:'3',name:'Member'}])
  const view=mount(EmployeeActions,{global,props:{row:{id:'9',account:'operator',accountType:777,roleIds:['3'],version:7}}})
  await click(view,'wave.assigned')
  await view.getComponent(DynamicFormDialog).get('.t-switch').trigger('click')
  await view.getComponent(DynamicFormDialog).get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenCalledWith('/users/9/roles',{method:'PUT',body:{roleIds:['3'],isAdmin:true,version:7}})
  expect(view.emitted('changed')).toHaveLength(1)
})

it.each([
  ['user.assign','space.roleIds'],['user.reset_password','space.reset'],['user.unlock','accounts.unlock'],
])('exposes only %s without a blanket user management grant',async (permission,key)=>{
  identity([permission])
  const store=useSessionStore()
  const route:Menu={...item('2','ROUTE'),permissionCode:'user.view',routePath:'/users'}
  expect(contextMenu([route],false,store.allowed).map(x=>x.path)).toEqual(['/users'])
  send.mockImplementation(async path=>path==='/roles/options'? [{id:'7',name:'Support'}] : path !== '/users' ? [] : page({
    id:'93',accountType:777,account:'operator',roleIds:['7'],version:4,lockedUntil:'2099-12-01T00:00:00Z',
  }))
  const view=mount(DirectoryPage,{global,props:{resource:'users'}})
  await flushPromises()
  expect(send.mock.calls.map(([url])=>url)).toEqual(['/users','/positions/options','/roles/options','/orgs/tree'])
  for (const action of ['common.add','common.edit','common.delete','common.detail','space.roleIds','space.reset','accounts.unlock']) {
    expect(view.findAll('.t-table tbody button').some(control=>actionName(control)===t(action))).toBe(action===key || action==='common.detail')
  }
  await click(view,key)
  if (permission==='user.assign') {
    const form=view.getComponent(DynamicFormDialog)
    expect(form.find('.t-switch').exists()).toBe(false)
    await form.get('form').trigger('submit')
    await flushPromises()
    expect(send).toHaveBeenCalledWith('/users/93/roles',{method:'PUT',body:{roleIds:['7'],version:4}})
  } else expect(send).toHaveBeenCalledWith('/users/93/'+(permission==='user.unlock'?'unlock':'reset-password'),expect.objectContaining({method:'POST'}))
})

async function openLanguages(view:VueWrapper) {
  await view.get('.language-trigger').trigger('click')
  await flushPromises()
  const panel=view.getComponent(MultiLangInput)
  const input=(code:string)=>panel.get<HTMLInputElement>('.translation-fields input[aria-label*="'+code+'"]')
  async function close(confirm:boolean) {
    await panel.findAll('button').find(btn=>btn.text()===t(confirm?'form.confirm':'common.cancel'))!.trigger('click')
    await flushPromises()
  }
  return { input, close }
}
const languagePage = () => page({code:'zh-CN',name:'中文'}, {code:'en-US',name:'English'}, {code:'fr',name:'French',active:false})
const createdId = '9100000000000000001'
it.each([
  ['menus','SysMenu','title',{title:'Orders',code:'orders',routePath:'/orders'}],
  ['dict-types','SysDictType','name',{name:'Currency',code:'currency'}],
  ['dict-items','SysDictData','label',{label:'CNY',value:'CNY'}],
] as const)('creates %s before submitting only the typed globe translations',async(resource,entityName,fieldName,values)=>{
  identity(['languages.manage','menus.manage','dict.manage'],true)
  useSessionStore().current!.isSuperAdmin=true
  send.mockImplementation(async (path,options)=>options?.method ? {id:createdId} : path==='/languages' ? languagePage() : page())
  const editor=mount(RecordEditor,{global,props:{resource,dictionary:{id:'12',isTenant:'Y'}}})
  await flushPromises()
  const field=(key:string)=>editor.findAllComponents(AdaptiveSelect).find(s=>s.props('ariaLabel')===t(labelKey(key)))!
  if (resource==='menus') {
    editor.getComponent(TSwitch).vm.$emit('update:modelValue',false)
    for (const [key,value] of Object.entries({menuType:'ROUTE',parentId:'0'})) field(key).vm.$emit('update:modelValue',value)
  }
  for (const key of resource==='menus' ? ['visible','keepAlive','affixTab'] : resource==='dict-types' ? ['sysFlag','isTenant'] : ['isDefault']) {
    const choices = editor.get('[data-field='+key+']')
    expect(choices.find('.t-is-checked').exists()).toBe(false)
    await choices.findAll('label.t-radio')[1].trigger('click')
  }
  editor.getComponent(TInputNumber).vm.$emit('update:modelValue',0)
  editor.getComponent(SysDict).vm.$emit('update:modelValue',1)
  await flushPromises()
  for(const [key,value] of Object.entries(values)) await editor.get('input[aria-label="'+t(labelKey(key))+'"]').setValue(value)
  expect(editor.find('.translation-fields').exists()).toBe(false)
  expect(send.mock.calls.some(([path])=>path==='/languages')).toBe(false)
  const dialog=await openLanguages(editor)
  expect(editor.findAll('.translation-fields input')).toHaveLength(2)
  await dialog.input('en-US').setValue('English title')
  await dialog.close(true)
  expect(editor.get('.language-trigger').classes()).toContain('filled')
  expect(send.mock.calls.some(([,opts])=>opts?.method)).toBe(false)
  await editor.get('form').trigger('submit')
  await flushPromises()
  expect(send.mock.calls.filter(([,opts])=>opts?.method)).toEqual([
    ['/'+resource,{method:'POST',body:expect.objectContaining(values)}],
    ['/lang-texts/batch',{method:'PUT',body:{entityName,entityId:createdId,fieldName,translations:[{langCode:'en-US',content:'English title'}]}}],
  ])
  expect(editor.emitted('saved')).toHaveLength(1)
})
it.each([
  {platform:true,ownerScope:'SYSTEM',editing:false}, {platform:true,ownerScope:'SYSTEM',editing:true},
  {platform:false,ownerScope:'TENANT',editing:false}, {platform:false,ownerScope:'TENANT',editing:true},
])('locks dictionary item ownership to $ownerScope even on an extensible type (editing=$editing)',async({platform,ownerScope,editing})=>{
  identity(['dict.manage'],platform)
  const item={id:'44',orderNo:0,isDefault:false,ownerScope,value:'CNY',label:'Currency',status:1,version:2}
  send.mockImplementation(async url=>url==='/dict-items/44' ? item : [])
  const editor=mount(RecordEditor,{global,props:{resource:'dict-items',target:editing?item:undefined,dictionary:{id:'1',isTenant:'Y'}}})
  await flushPromises()
  const scope=editor.get('[data-field=ownerScope]')
  expect(scope.findComponent(AdaptiveSelect).exists()).toBe(false)
  const input=scope.get<HTMLInputElement>('input').element
  expect(input.readOnly).toBe(true)
  expect(input.value).toBe(t('space.'+ownerScope))
  if (!editing) {
    for (const key of ['label','value'] as const) await editor.get('input[aria-label="'+t(labelKey(key))+'"]').setValue(item[key])
    await editor.findAll('[data-field=isDefault] label.t-radio')[1].trigger('click')
    editor.getComponent(TInputNumber).vm.$emit('update:modelValue',0)
    editor.getComponent(SysDict).vm.$emit('update:modelValue',1)
  }
  await editor.get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenCalledWith(editing?'/dict-items/44':'/dict-items',{
    method:editing?'PUT':'POST',body:expect.objectContaining({ownerScope,dictTypeId:'1'}),
  })
})
it('writes a company override against the inherited dictionary item without changing its identity',async()=>{
  identity(['dict.manage'])
  const item = {id:'44',tenantId:'0',dictTypeId:'1',orderNo:0,isDefault:false,ownerScope:'SYSTEM',
    source:'SYSTEM',value:'CNY',label:'Currency',status:1,version:4}
  send.mockImplementation(async url=>url==='/dict-items/44' ? item : [])
  const view = mount(RecordEditor,{global,props:{resource:'dict-items',target:item,dictionary:{id:'1',isTenant:'Y'}}})
  await flushPromises()
  expect(view.get<HTMLInputElement>('[data-field=ownerScope] input').element.value).toBe(t('space.TENANT'))
  await view.get('[data-field=label] input').setValue('Local currency')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenCalledWith('/dict-items/44',{
    method:'PUT',body:expect.objectContaining({ownerScope:'TENANT',dictTypeId:'1',value:'CNY',label:'Local currency',version:4}),
  })
})
it('loads tenant item translations, guards edits and retries a partial save without rewriting the record',async()=>{
  identity(['dict.manage'])
  const item={id:'44',orderNo:0,isDefault:false,ownerScope:'TENANT',value:'CNY',label:'Source',status:1,version:2}
  let retries=0
  send.mockImplementation(async (url,opts)=>{
    if(url==='/dict-items/44') return item
    if(url==='/content-translations' && !opts?.method) return [{langCode:'en-US',content:'Previous'}]
    if(++retries===1) throw new Error('retry me')
    return []
  })
  const editor=mount(RecordEditor,{global,props:{resource:'dict-items',target:item,dictionary:{id:'1',isTenant:'Y'}}})
  await flushPromises()
  const dialog=await openLanguages(editor)
  expect(dialog.input('en-US').element.value).toBe('Previous')
  await dialog.input('en-US').setValue('')
  await dialog.close(true)
  vi.mocked(dialogs.confirmAction).mockRejectedValueOnce('cancel')
  await click(editor,'common.cancel')
  expect(dialogs.confirmAction).toHaveBeenCalled()
  expect(editor.emitted('close')).toBeUndefined()
  await editor.get('form').trigger('submit')
  await flushPromises()
  expect(editor.emitted('saved')).toBeUndefined()
  expect(editor.text()).toContain(t('translation.partial'))
  await editor.get('form').trigger('submit')
  await flushPromises()
  expect(send.mock.calls.filter(([,o])=>o?.method).map(([url])=>url)).toEqual(['/dict-items/44','/content-translations','/content-translations'])
  expect(send).toHaveBeenLastCalledWith('/content-translations',{method:'PUT',body:{
    entityName:'SysDictData',entityId:'44',fieldName:'label',translations:[{langCode:'en-US',content:''}],
  }})
  expect(editor.emitted('saved')).toHaveLength(1)
})
it('omits translation actions for both read-only enums and editable items on the list',async()=>{
  identity(['languages.manage','dict.manage'],true)
  useSessionStore().current!.isSuperAdmin=true
  send.mockResolvedValue(page({id:'41',isEnum:true,label:'Enum'},{id:'42',label:'Editable',ownerScope:'SYSTEM'}))
  const view=mount(DirectoryPage,{global,props:{resource:'dict-items',dictionary:{id:'12',code:'status'}}})
  await flushPromises()
  const rows=view.findAll('tbody tr')
  const headers=view.findAll('thead th').map(th=>th.text())
  expect(Number(tableColumn(view,'ownerScope').width)).toBeGreaterThanOrEqual(120)
  expect(Number(tableColumn(view,'readOnly').width)).toBeGreaterThanOrEqual(80)
  const source=headers.indexOf(t('space.ownerScope'))
  expect(source).toBeGreaterThan(0)
  expect(headers[source+1]).toBe(t('oa.access.READONLY'))
  expect(rows.map(row=>row.findAll('td')[source].get('.t-tag').text())).toEqual([t('dictionary.enum'),t('space.sysFlag')])
  expect(rows.map(row=>row.findAll('td')[source+1].get('.boolean-tag').text())).toEqual([t('common.yes'),t('common.no')])
  for (const row of rows) {
    expect(row.findAll('button').map(actionName)).not.toContain(t('localization.content'))
    expect(row.find('.language-trigger').exists()).toBe(false)
  }
  expect(rows[0].findAll('button').some(b => actionName(b) === t('common.edit'))).toBe(false)
  expect(rows[1].findAll('button').some(b => actionName(b) === t('common.edit'))).toBe(true)
  const previous = localeState.code
  try {
    localeState.code = 'en-US'
    await flushPromises()
    expect(Number(tableColumn(view,'ownerScope').width)).toBeGreaterThanOrEqual(156)
    expect(Number(tableColumn(view,'readOnly').width)).toBeGreaterThanOrEqual(100)
    expect(view.findAll('thead th')[source+1].text()).toBe(t('oa.access.READONLY'))
  } finally { localeState.code = previous }
})

it('isolates language dialog edits until confirmed and reflects the current translation in the main field',async()=>{
  identity(['menus.manage','languages.manage'],true)
  const target={...group,parentId:'0',title:'Source',version:2,status:1,keepAlive:false,affixTab:true}
  const code=localeState.code
  send.mockImplementation(async (url,options)=>options?.method ? target : url==='/menus/1' ? target :
    url==='/languages' ? languagePage() : url==='/lang-texts' ? page({langCode:code,content:'Existing translation'}) : page())
  const editor=mount(RecordEditor,{global,props:{resource:'menus',target}})
  await flushPromises()
  const main=editor.get<HTMLInputElement>('.multi-lang-input input')
  expect(main.element.value).toBe('Source')
  const first=await openLanguages(editor)
  expect(first.input(code).element.value).toBe('Existing translation')
  await first.input(code).setValue('Cancelled')
  await first.close(false)
  expect(main.element.value).toBe('Source')
  const second=await openLanguages(editor)
  expect(second.input(code).element.value).toBe('Existing translation')
  await second.input(code).setValue('Updated')
  await second.close(true)
  expect(main.element.value).toBe('Updated')
  await main.setValue('')
  await main.setValue('Revised')
  const third=await openLanguages(editor)
  expect(third.input(code).element.value).toBe('Revised')
  await third.close(true)
  expect(send.mock.calls.filter(([url])=>url==='/lang-texts')).toHaveLength(1)
  expect(send.mock.calls.some(([,opts])=>opts?.method)).toBe(false)
  await editor.get('form').trigger('submit')
  await flushPromises()
  expect(send.mock.calls.filter(([,opts])=>opts?.method)).toEqual([
    ['/menus/1',{method:'PUT',body:expect.objectContaining({title:'Revised',version:2})}],
    ['/lang-texts/batch',{method:'PUT',body:{entityName:'SysMenu',entityId:'1',fieldName:'title',translations:[{langCode:code,content:'Revised'}]}}],
  ])
})
it('keeps a plain input without translation permissions and never loads language options',async()=>{
  identity(['menus.manage'],true)
  send.mockResolvedValue(page())
  const editor=mount(RecordEditor,{global,props:{resource:'menus'}})
  await flushPromises()
  expect(editor.find('.language-trigger').exists()).toBe(false)
  expect(editor.find('.language-trigger').exists()).toBe(false)
  await editor.get('.multi-lang-input input').setValue('Original')
  expect(send.mock.calls.map(([url])=>url)).toEqual(['/menus'])
})
it.each(['new','N','Y'])('requires explicit dictionary flags and locks the built-in choice after protection (%s)',async(flag)=>{
  identity(['dict.manage'],true)
  useSessionStore().current!.isSuperAdmin=true
  const target=flag==='new' ? undefined : {id:'23',name:'Color',code:'color',orderNo:0,sysFlag:flag,isTenant:'Y',status:1,version:4}
  send.mockResolvedValue(target ?? {id:createdId})
  const editor=mount(RecordEditor,{global,props:{resource:'dict-types',target}})
  await flushPromises()
  const control=editor.get('[data-field=sysFlag]')
  expect(control.get<HTMLInputElement>('input').element.disabled).toBe(flag==='Y')
  expect(control.find('.t-is-checked').exists()).toBe(!!target)
  if(flag==='Y')return
  await control.get('label.t-radio').trigger('click')
  expect(control.get('.t-is-checked').text()).toBe('Yes')
  if(!target){
    editor.getComponent(TInputNumber).vm.$emit('update:modelValue',0)
    editor.getComponent(SysDict).vm.$emit('update:modelValue',1)
    await editor.get('input[aria-label="'+t('common.name')+'"]').setValue('Color')
    await editor.get('input[aria-label="'+t('common.code')+'"]').setValue('color')
    await editor.get('form').trigger('submit')
    expect(editor.get('[data-field=isTenant] [role=alert]').text()).toContain(t('space.isTenant'))
    await editor.get('[data-field=isTenant] label.t-radio').trigger('click')
    expect(editor.find('[data-field=isTenant] [role=alert]').exists()).toBe(false)
  }
  await editor.get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenLastCalledWith(target?'/dict-types/23':'/dict-types',
    {method:target?'PUT':'POST',body:expect.objectContaining({sysFlag:'Y'})})
})
it('locks the required built-in flag to N on tenant dictionary creation',async()=>{
  identity(['dict.manage'])
  send.mockResolvedValue({id:createdId})
  const editor=mount(RecordEditor,{global,props:{resource:'dict-types'}})
  await flushPromises()
  expect(editor.text()).not.toContain(t('space.sysFlag'))
  expect(editor.findAll('[data-field=isTenant] input[type=radio]')).toHaveLength(1)
  expect(editor.find('[data-field=isTenant] .t-is-checked').exists()).toBe(false)
  await editor.get('[data-field=isTenant] label.t-radio').trigger('click')
  editor.getComponent(TInputNumber).vm.$emit('update:modelValue',0)
  editor.getComponent(SysDict).vm.$emit('update:modelValue',1)
  await editor.get('input[aria-label="'+t('common.name')+'"]').setValue('Color')
  await editor.get('input[aria-label="'+t('common.code')+'"]').setValue('color')
  await editor.get('form').trigger('submit')
  await flushPromises()
  expect(send.mock.calls[0][1]?.body).toHaveProperty('sysFlag','N')
})

it('clears the current translation without emptying the original required field',async()=>{
  identity(['languages.manage','dict.manage'],true)
  useSessionStore().current!.isSuperAdmin=true
  const code=localeState.code
  const target={id:'99',name:'Original',code:'color',orderNo:0,sysFlag:'N',isTenant:'Y',status:1,version:2}
  send.mockImplementation(async (url,opts)=>opts?.method ? target : url==='/languages' ? languagePage() :
    url==='/lang-texts' ? page({langCode:code,content:'Previous'}) : target)
  const editor=mount(RecordEditor,{global,props:{resource:'dict-types',target}})
  await flushPromises()
  const dialog=await openLanguages(editor)
  await dialog.input(code).setValue('')
  await dialog.close(true)
  expect(editor.get<HTMLInputElement>('.multi-lang-input input').element.value).toBe('Original')
  await editor.get('form').trigger('submit')
  await flushPromises()
  expect(send).toHaveBeenLastCalledWith('/lang-texts/batch',{method:'PUT',body:{
    entityName:'SysDictType',entityId:'99',fieldName:'name',translations:[{langCode:code,content:''}],
  }})
})

it('lets the full company name wrap inside the fixed-width tenant list', async () => {
  identity(['system.tenants.view'],true)
  const name='杭州云栖会展服务有限公司'
  send.mockImplementation(async url=>url.endsWith('/options') ? [] : page({...role,name}))
  const view=mount(DirectoryPage,{global,props:{resource:'tenants'}})
  try {
    await flushPromises()
    const column = tableColumn(view,'name')
    expect(column.ellipsis).toBe(false)
    const label = view.get('tbody td:first-child .record-cell')
    expect(label.text()).toContain(name)
    expect(label.find('.whitespace-normal.wrap-anywhere').exists()).toBe(true)
  } finally { view.unmount() }
})

it('waits for grantable menus before presenting a role and releases the overlay on a failed detail', async () => {
  identity(['role.view'])
  let finish!: (menus:typeof group[]) => void
  send.mockResolvedValueOnce(role).mockImplementationOnce(() => new Promise(resolve => { finish=resolve }))
  const options = {props:{id:'88',resource:'roles' as const},global:{stubs:{teleport:true,MenuChoices:true}}}
  const view = mount(RecordDetails,options)
  await flushPromises()
  expect(send).toHaveBeenLastCalledWith('/roles/grantable-menus')
  expect(view.find('.page-dialog').exists()).toBe(false)
  finish([group])
  await flushPromises()
  expect(view.get('.page-dialog .detail-grid').text()).toContain(role.name)
  view.unmount()
  send.mockRejectedValueOnce(new Error('Access unavailable'))
  const failed = mount(RecordDetails,options)
  await flushPromises()
  expect(failed.get('.page-dialog').text()).toContain(t('common.retry'))
})
