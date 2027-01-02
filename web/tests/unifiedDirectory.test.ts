import { openPopup } from './controlQueries'
import DictTag from '../src/components/DictTag.vue'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import { afterEach, beforeEach, expect, expectTypeOf, it, vi } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import MenuIconPicker from '../src/components/icons/MenuIconPicker.vue'
import { initialStatus } from '../src/modules/tenancy/composables/sessionStore'
import { t } from '../src/modules/configuration/composables/messageStore'
import SysDict from '../src/components/SysDict.vue'
import AuditActor from '../src/modules/operations/components/AuditActor.vue'
import RecordEditor from '../src/modules/organization/components/RecordEditor.vue'
import { payload, writable, resources, labelKey, type Resource } from '../src/modules/organization/model/resources'
import { useSessionStore, type Identity, type Menu } from '../src/modules/tenancy/composables/sessionStore'
import { contextMenu } from '../src/layout/contextMenu'
import { request } from '../src/utils/apiClient'
import { defaultTexts } from '../src/modules/configuration/model/localeTexts'
import { englishFallbacks } from '../src/modules/configuration/model/englishFallbacks'
import type { paths } from '../src/types/v1.generated'

vi.mock('../src/utils/apiClient', async original => ({ ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(),
  readPaginationConfiguration: () => ({ defaultSize: 10, maxSize: 100, options: [10, 100] }) }))
const api = vi.mocked(request)
const id = '912345678912345678'
const local = { id: '1' }
const base = { id, userId: '2', tenantId:local.id,isSuperAdmin:false,tenant: local, permissions: ['dict.manage', 'role.manage', 'system.tenants.manage'] }
const option = { label: 'First', value: '0', tagType: 'success' }
const menu = { id: '3', code: 'role', title: 'Roles', superAdminOnly:false, menuType: 'ROUTE', routePath: '/roles', visible: true, sortNo: 1 } as Menu
beforeEach(() => {
  setActivePinia(createPinia())
  const session = useSessionStore()
  session.current = base as unknown as Identity
  session.dicts = { choice: [option, { label: 'Second', value: '1' }], common_status: [{ label: 'Enabled', value: '1' }] }
  api.mockReset()
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => { vi.unstubAllGlobals() })

it.each([
  ['tenant_type','1','共享库(Id)'], ['data_scope','5','Custom departments'],
])('respects labels published by the %s dictionary', (code,value,label) => {
  useSessionStore().dicts[code]=[{value,label}]
  const view=mount(SysDict,{props:{code,modelValue:value}})
  try { expect(view.get('.dict-tag').text()).toBe(label) } finally { view.unmount() }
})

it('renders zero and multiple values, filters and formats tags without changing the cache', () => {
  const view = mount(SysDict, { props: { code: 'choice', modelValue: [0, 1], filter: row => row.value === '0', formatter: row => row.label + '!' } })
  expect(view.get('.dict-tag').attributes('data-kind')).toBe('success')
  expect(view.get('.dict-tag').text()).toBe('First!')
  expect(view.findAll('.dict-tag')).toHaveLength(1)
  expect(view.text()).not.toContain('Second')
  expect(useSessionStore().dicts.choice[0]).toEqual(option)
  view.unmount()
})
it.each(['radio','radio-button','checkbox'] as const)('keeps numeric selection in %s mode', async mode => {
  const view = mount(SysDict, { props: { mode, code: 'choice', modelValue: mode === 'checkbox' ? [0] : 0 }, attachTo: document.body })
  if (mode === 'checkbox') await view.findAll('input')[1].setValue(true)
  else await view.findAll('label')[1].trigger('click')
  expect(view.emitted('update:modelValue')?.at(-1)).toEqual([mode === 'checkbox' ? [0,1] : 1])
  view.unmount()
})
it.each([false,true])('uses the actual select and updates when tenant dictionaries change, multiple=%s', async multiple => {
  const view = mount(SysDict, { props: { mode: 'select', code: 'choice', multiple, modelValue: multiple ? ['0'] : '0' } })
  await flushPromises()
  const label = () => multiple ? view.text() : view.get<HTMLInputElement>('input').element.value
  expect(label()).toContain('First')
  useSessionStore().dicts = { choice: [{ ...option, label: 'Tenant B' }] }
  await flushPromises()
  expect(label()).toContain('Tenant B')
  const value = multiple ? ['0','1'] : '1'
  view.getComponent(AdaptiveSelect).vm.$emit('update:modelValue', value)
  expect(view.emitted('change')?.at(-1)).toEqual([value])
  view.unmount()
})
it('hides system routes and buttons in the tenant and only allows eligible dictionary overrides', () => {
  const session = useSessionStore()
  const rows = [menu, { ...menu, menuType: 'BUTTON' }, { ...menu, superAdminOnly:true },
    { ...menu, permissionCode: 'system.tenants.manage' }, { ...menu, routePath: '/unknown' }] as Menu[]
  expect(contextMenu(rows, false, () => true).map(item => item.path)).toEqual(['/roles'])
  const item = { ownerScope: 'TENANT' }
  const type = { isTenant: 'Y' }
  expect(writable(session, 'dict-items', item, type)).toBe(true)
  expect(writable(session, 'dict-items', item, { ...type, isEnum: true })).toBe(false)
  expect(writable(session, 'dict-items', { ownerScope: 'SYSTEM' }, type)).toBe(true)
  expect(writable(session, 'dict-items', { ownerScope: 'SYSTEM' }, {isTenant:'N'})).toBe(false)
  expect(writable(session, 'dict-types')).toBe(true)
  expect(writable(session, 'dict-types',{ownerScope:'SYSTEM'})).toBe(false)
  expect(writable(session, 'dict-types',{ownerScope:'TENANT',tenantId:local.id})).toBe(true)
  expect(writable(session, 'dict-types',{ownerScope:'TENANT',tenantId:'another'})).toBe(false)
  expect(writable(session, 'tenants')).toBe(false)
  session.current = { ...session.current!, tenantId:'0',isSuperAdmin:true,tenant:{...session.tenant!,id:'0'} }
  expect(writable(session, 'dict-items', item, type)).toBe(false)
  expect(writable(session, 'dict-items', { ownerScope: 'SYSTEM' }, type)).toBe(true)
})
it('submits only the correct fields for Id and Db including optimistic versions', () => {
  const model = { code: 'abc', name: 'Example', tenantType: 1, status: 1, configId: 'db', connection: '', slaveConnections: '', dbType: 2, adminAccount: 'demo' }
  const created = payload('tenants', model)
  expect(created).not.toHaveProperty('configId')
  expect(created).toHaveProperty('adminAccount', 'demo')
  const db = payload('tenants', { ...model, tenantType: 2 }, { version: 8 })
  expect(db).toMatchObject({ configId: 'db', dbType: 2, tenantType: 2, version: 8 })
  for (const field of ['adminAccount','adminPassword','connection','slaveConnections']) expect(db).not.toHaveProperty(field)
  expect(payload('roles', { dataScope: 4, customOrgIds: [id] }).customOrgIds).toEqual([])
})
it('prefers enabled dictionary defaults on creation and keeps required enums empty without a default', async () => {
  const session = useSessionStore()
  session.dicts.org_type = [
    { label:'Old', value:'old', status:2, isDefault:true },
    { label:'Team', value:'702', status:1, isDefault:true },
  ]
  api.mockResolvedValueOnce([]).mockResolvedValueOnce([])
  const view = mount(RecordEditor, { props:{ resource:'orgs' },
    global:{ stubs:{ PageDialog:{ template:'<div><slot/></div>' } } } })
  await flushPromises()
  const types = view.findAllComponents(SysDict)
  expect(types.find(c => c.props('code') === 'org_type')?.props('modelValue')).toBe('702')
  expect(types.find(c => c.props('code') === 'common_status')?.props('modelValue')).toBeUndefined()
  const body = payload('users', { gender:0 })
  expect(body.gender).toBe(0)
  expect(body.employeeStatus).toBeNull()
  expect(body.status).toBeNull()
  view.unmount()
})
it('role editor only checks the actual grants, omits platform children and requires custom departments', async () => {
  const row = { id, name: 'Example', code: 'test', version: 3, sortNo: 0, dataScope: 5, menuIds: ['3'], status: 1, customOrgIds: [] }
  api.mockResolvedValueOnce(row).mockResolvedValueOnce([{ id, name: 'Dept' }]).mockResolvedValueOnce([
    { ...menu, children: [{ ...menu, menuType: 'BUTTON', title: 'Add', id: '4' }, { ...menu, superAdminOnly:true, id: '5', title: 'Blocked' }] },
  ])
  const view = mount(RecordEditor, { props: { resource: 'roles', target: row },
    global: { stubs: { PageDialog: { template: '<div><slot/><slot name="footer"/></div>' } } } })
  await flushPromises()
  expect(view.get<HTMLInputElement>('[data-menu-id="3"] input').element.checked).toBe(true)
  expect(view.get<HTMLInputElement>('[data-menu-id="4"] input').element.checked).toBe(false)
  expect(view.find('[data-menu-id="5"]').exists()).toBe(false)
  await view.get('form').trigger('submit')
  expect(api).toHaveBeenCalledTimes(3)
  view.findAllComponents(AdaptiveSelect).find(s => s.props('multiple'))!.vm.$emit('update:modelValue',[id])
  await view.get('form').trigger('submit')
  expect(api).toHaveBeenCalledTimes(3)
  expect(view.get('.comparison').text()).toContain('Dept')
  await view.get('button.t-button--theme-primary').trigger('click')
  expect(api).toHaveBeenCalledWith('/roles/' + id, { method: 'PUT', body: expect.objectContaining({
    version: 3, dataScope: 5, customOrgIds: [id], menuIds: ['3'],
  }) })
  view.unmount()
})

type Fields<S extends string> = S extends `${infer A} ${infer B}` ? A | Fields<B> : S
type ExtraFields = { [R in Resource]: Exclude<Fields<typeof resources[R]['fields']>,
  keyof NonNullable<paths[`/api/v1/${R}`]['post']['requestBody']>['content']['application/json'] & keyof NonNullable<paths[`/api/v1/${R}/{id}`]['put']['requestBody']>['content']['application/json']> }[Resource]
it('every configurable field has a bilingual label and belongs to its OpenAPI input', () => {
  expectTypeOf<ExtraFields>().toBeNever()
  for (const resource of Object.values(resources)) {
    const keys = new Set(resource.fields.split(' '))
    for (const key of keys) {
      expect(defaultTexts[labelKey(key)]).toBeTruthy()
      expect(englishFallbacks[labelKey(key)]).toBeTruthy()
    }
  }
})

async function newForm(resource: Resource, attachTo?:HTMLElement) {
  api.mockImplementation(async (path: string) => path === '/menus' || path === '/tenant-packages' || path === '/users'
    ? { items:[], total:0, page:1, pageSize:10 }
    : path === '/positions/options' ? [{id:'8',name:'A'}, {id:'9',name:'B'}] : [])
  const view = mount(RecordEditor, { props:{ resource }, attachTo,
    global:{ stubs:{ PageDialog:{ template:'<div><slot/></div>' } } } })
  await flushPromises()
  const dict = (code:string) => view.findAllComponents(SysDict).find(item => item.props('code') === code)!
  const select = (key:string) => view.findAllComponents(AdaptiveSelect).find(item => item.props('ariaLabel') === t(labelKey(key)))!
  return { view, dict, select }
}

it.each([['menus','title'],['positions','name'],['tenants','name']] as const)('%s 新建时只在首个必填字段下报错并移入焦点', async (resource, key) => {
  useSessionStore().current = {
    ...base, tenantId:'0',isSuperAdmin:true,tenant:{...local,id:'0'}, permissions:['menus.manage','position.manage','system.tenants.manage'],
  } as unknown as Identity
  const { view } = await newForm(resource, document.body)
  try {
    const form = view.get('form')
    expect(form.element.noValidate).toBe(true)
    await form.trigger('submit')
    await flushPromises()
    const field = view.get('[data-field=' + key + ']')
    expect(field.get('.field-error[role=alert]').text()).toBe(t('form.required',{label:t(labelKey(key))}))
    expect(field.element.contains(document.activeElement)).toBe(true)
    expect(api.mock.calls.some(([,options]) => options?.method === 'POST')).toBe(false)
  } finally { view.unmount() }
})

it('审计主体名称与本地化类型相同时仅展示一份', async () => {
  const name = t('audit.actor.SYSTEM')
  const view = mount(AuditActor, {props:{name:' ' + name + ' ',type:'SYSTEM'}})
  expect(view.text()).toBe(name)
  await view.setProps({name:'Owner'})
  expect(view.text()).toBe('Owner · ' + name)
  await view.setProps({name:undefined})
  expect(view.text()).toBe(name)
  view.unmount()
})

it.each([true,false])('waits for tenant reference data before the first dialog mount (success=%s)', async success => {
  useSessionStore().current={...base,tenantId:'0',isSuperAdmin:true,tenant:{...local,id:'0'}} as unknown as Identity
  let release!: () => void
  const loading = new Promise<void>(resolve => { release=resolve })
  api.mockImplementation(async path => {
    if (path==='/tenant-packages') return {items:[],total:0,page:1,pageSize:10}
    await loading
    if (!success) throw new Error('Menu unavailable')
    return []
  })
  const view = mount(RecordEditor,{props:{resource:'tenants'},attachTo:document.body,
    global:{stubs:{transition:false}}})
  try {
    await flushPromises()
    expect(api).toHaveBeenCalledWith('/tenant-packages/grantable-menus')
    expect(document.querySelector('.page-dialog')).toBeNull()
    if (success) {
      await vi.waitFor(()=>expect(document.querySelector('.t-loading__fullscreen')).toBeTruthy())
      expect(document.querySelector('.t-dialog__ctx')).toBeNull()
    }
    release()
    await flushPromises()
    expect(document.querySelector('.t-loading__fullscreen')).toBeNull()
    const dialog = document.querySelector('.page-dialog')!
    expect(document.querySelectorAll('.page-dialog')).toHaveLength(1)
    expect(dialog.textContent).not.toContain(t('common.loading'))
    expect(!!dialog.querySelector('form.directory-fields')).toBe(success)
    if (!success) expect(dialog.querySelector('.t-alert')).toBeTruthy()
  } finally { release(); view.unmount() }
})

async function tenantValidationForm(width:number) {
  useSessionStore().current={...base,tenantId:'0',isSuperAdmin:true,tenant:{...local,id:'0'}} as unknown as Identity
  api.mockImplementation(async path=>path==='/tenant-packages' ? {items:[],total:0,page:1,pageSize:10} : [])
  const frames:FrameRequestCallback[]=[]
  vi.stubGlobal('requestAnimationFrame',(callback:FrameRequestCallback)=>frames.push(callback))
  const view=mount(RecordEditor,{props:{resource:'tenants'},attachTo:document.body,
    global:{stubs:{transition:false,PageDialog:{template:'<div class="t-dialog__body"><slot/></div>'}}}})
  await flushPromises()
  const dialog=view.get<HTMLElement>('.t-dialog__body').element
  const top=width===390 ? 125.52 : 130.88
  const measure=vi.spyOn(HTMLElement.prototype,'getBoundingClientRect')
  function position(key:string, offset:()=>number) {
    const field=view.get<HTMLElement>('[data-field='+key+']').element
    measure.mockImplementation(function(this:HTMLElement) {
      if(this===dialog) return new DOMRect(0,top,width,560)
      const y=top+offset()-dialog.scrollTop
      if(this===field) return new DOMRect(0,y,width,field.querySelector('.form-feedback-enter-active')?60:90)
      if(this.matches('.field-error')) return new DOMRect(0,y+68,width,this.matches('.form-feedback-enter-active')?0:22)
      return new DOMRect()
    })
    return field
  }
  const save=async()=>{await view.get('form').trigger('submit'); await flushPromises()}
  const settle=async()=>{
    for(let i=0;i<2;i++) frames.splice(0).forEach(callback=>callback(performance.now()))
    await flushPromises()
  }
  return {view,dialog,top,position,save,settle,close:()=>{measure.mockRestore(); view.unmount()}}
}

it.each([390,1920])('新建租户名称及提示可见时不滚动，保留完整分组标题（%ipx）',async width=>{
  const {dialog,position,save,settle,close}=await tenantValidationForm(width)
  try {
    const field=position('name',()=>52)
    await save()
    expect(dialog.scrollTop).toBe(0)
    await settle()
    expect(dialog.scrollTop).toBe(0)
    expect(field.contains(document.activeElement)).toBe(true)
    expect(field.querySelector('.field-error')).toBeTruthy()
  } finally { close() }
})

it.each([[390,'name','code'],[1920,'code','tenantType']] as const)(
  '新建租户前一提示退出后一次保存即可看到下一项完整标签、控件与提示（%ipx）',async (width,previous,key)=>{
    const {view,dialog,top,position,save,settle,close}=await tenantValidationForm(width)
    try {
      if(previous==='code') await view.get('[data-field=name] input').setValue('星辰智造')
      await save()
      await settle()
      const old=view.get<HTMLElement>('[data-field='+previous+'] .field-error').element
      // 旧提示比新提示稍晚退场，移除后上一行的提示和间距合计缩短 29.75px。
      old.style.transitionDuration='1s'
      await view.get('[data-field='+previous+'] input').setValue('Branch')
      const field=position(key,()=>130+(old.isConnected?29.75:0))
      dialog.scrollTop=320
      await save()
      await settle()
      expect(old.isConnected).toBe(true)
      old.dispatchEvent(new Event('transitionend'))
      await flushPromises()
      expect(old.isConnected).toBe(false)
      expect(dialog.scrollTop).toBeCloseTo(110)
      expect(field.getBoundingClientRect().top).toBeCloseTo(top+20)
      expect(field.querySelector('b')?.textContent).toContain('*')
      expect(field.contains(document.activeElement)).toBe(true)
      expect(field.querySelector('.field-error')!.getBoundingClientRect().bottom).toBeLessThanOrEqual(top+560)
    } finally { close() }
  })

it.each([false,true])('新建租户提示展开后只补滚当前字段被遮住的部分，已移开焦点=%s',async moved=>{
  const {view,dialog,top,position,save,settle,close}=await tenantValidationForm(390)
  try {
    const field=position('name',()=>488)
    await save()
    expect(dialog.scrollTop).toBe(0)
    const code=view.get<HTMLInputElement>('[data-field=code] input').element
    if(moved) code.focus()
    await settle()
    if(moved) {
      expect(dialog.scrollTop).toBe(0)
      expect(document.activeElement).toBe(code)
    } else {
      expect(field.querySelector('.field-error')!.getBoundingClientRect().bottom).toBeCloseTo(top+560-20)
    }
  } finally { close() }
})

it('requires an administrator name and either a package or explicit menu grants when creating tenants',async()=>{
  useSessionStore().current={...base,tenantId:'0',isSuperAdmin:true,tenant:{...local,id:'0'}} as unknown as Identity
  api.mockImplementation(async (path:string)=>path==='/tenant-packages/grantable-menus' ? [menu] :
    path==='/tenant-packages' ? {items:[],total:0,page:1,pageSize:10} : {id})
  const view=mount(RecordEditor,{props:{resource:'tenants'},attachTo:document.body,
    global:{stubs:{PageDialog:{template:'<div class="t-dialog__body"><slot/></div>'}}}})
  try {
    await flushPromises()
    const dialog=view.get<HTMLElement>('.t-dialog__body').element
    const geometry = vi.spyOn(HTMLElement.prototype,'getBoundingClientRect')
    const save=async()=>{await view.get('form').trigger('submit'); await flushPromises()}
    async function check(key:string, message:string) {
      const area = view.get<HTMLElement>(key==='grant'?'[data-grant]':'[data-field='+key+']')
      const top = key==='grant' ? 1520 : key==='adminRealName' ? 960 : 220
      dialog.scrollTop = 320
      geometry.mockImplementation(function (this:HTMLElement) {
        if (this===dialog) return new DOMRect(0,100,900,600)
        if (this===area.element) return new DOMRect(0,top-dialog.scrollTop,420,key==='grant'?1400:80)
        if (this.matches('[role=alert]')) return new DOMRect(0,top-dialog.scrollTop+(key==='grant'?0:60),420,20)
        return new DOMRect()
      })
      await save()
      expect(dialog.scrollTop).toBe(top-100-20)
      expect(view.findAll('[role=alert]')).toHaveLength(1)
      expect(area.get('[role=alert]').text()).toBe(message)
      expect(area.element.contains(document.activeElement)).toBe(true)
      expect(api).not.toHaveBeenCalledWith('/tenants',expect.anything())
    }
    for (const key of ['name','code','adminAccount','adminRealName']) {
      if (key==='adminAccount') {
        for (const field of view.findAllComponents(SysDict)) field.vm.$emit('update:modelValue',1)
      }
      await check(key,t('form.required',{label:t(labelKey(key))}))
      await view.get('[data-field='+key+'] input').setValue(key==='adminRealName'?'Admin':'Branch')
    }
    await check('grant',t('editor.requireGrant'))
    await view.get('[data-menu-id="3"] input').setValue(true)
    expect(view.find('[role=alert]').exists()).toBe(false)
    await save()
    expect(api).toHaveBeenCalledWith('/tenants',{method:'POST',body:expect.objectContaining({
      grantedMenuIds:['3'],adminRealName:'Admin',tenantType:1,status:1,
    })})
  } finally { vi.restoreAllMocks(); view.unmount() }
})

it('starts without a tenant type and only reveals connection fields for a dedicated database',async () => {
  const {view,dict} = await newForm('tenants')
  expect(dict('tenant_type').props('modelValue')).toBeUndefined()
  expect(dict('tenant_status').props('modelValue')).toBeUndefined()
  expect(view.findAll('.editor-heading').map(h=>h.text())).toEqual(['editor.basics','editor.brand','editor.admin'].map(k=>t(k)))
  dict('tenant_type').vm.$emit('update:modelValue',2)
  await flushPromises()
  expect(view.findAll('.editor-heading')[1].text()).toBe(t('editor.database'))
  expect(view.get('input[placeholder*="portal.example.com"]')).toBeTruthy()
  view.unmount()
})

it('retains a dedicated tenant on edit and hides the new administrator section',async () => {
  const tenant = { id:'21', code:'west', name:'West', tenantType:2, status:2, version:8 }
  const session = useSessionStore()
  session.current = { ...base, tenantId:'0',isSuperAdmin:true,tenant:{...local,id:'0'} } as unknown as Identity
  api.mockResolvedValueOnce(tenant)
  const view = mount(RecordEditor, { props:{resource:'tenants',target:tenant},
    global:{stubs:{PageDialog:{template:'<div><slot/></div>'}}} })
  await flushPromises()
  expect(view.findAll('.editor-heading').map(h=>h.text())).toEqual(['editor.basics','editor.database','editor.brand'].map(key=>t(key)))
  expect(view.findAllComponents(SysDict).find(d=>d.props('code')==='tenant_status')?.props('modelValue')).toBe(2)
  view.unmount()
})

it('prefers enabled defaults to suggestions and leaves scope empty when no role default exists',async () => {
  const session = useSessionStore()
  session.dicts.common_status = [{label:'Disabled',value:'2',isDefault:true}]
  expect(initialStatus([{label:'Old',value:2,status:2,isDefault:true}])).toBeUndefined()
  const {view,dict} = await newForm('roles')
  expect(dict('common_status').props('modelValue')).toBe(2)
  expect(dict('data_scope').props('modelValue')).toBeUndefined()
  view.unmount()
  session.dicts.data_scope = [{label:'Dept',value:'3',isDefault:true}]
  const next = await newForm('roles')
  expect(next.dict('data_scope').props('modelValue')).toBe(3)
  next.view.unmount()
})

it('applies a selected no option to menu flags and clears the missing grant error after package selection', async () => {
  const session = useSessionStore()
  session.current = {...base,tenantId:'0',isSuperAdmin:true,tenant:{...local,id:'0'}} as unknown as Identity
  session.dicts.yes_no = [{value:'1',label:'Yes'}, {value:'2',label:'No',isDefault:true}]
  const {view} = await newForm('menus')
  for (const key of ['visible','keepAlive','affixTab']) {
    expect(view.get('[data-field='+key+'] .t-is-checked').text()).toBe('No')
  }
  view.unmount()
  const form = await newForm('tenants')
  for (const key of ['name','code','adminAccount','adminRealName']) await form.view.get('[data-field='+key+'] input').setValue('Branch')
  for (const field of form.view.findAllComponents(SysDict)) field.vm.$emit('update:modelValue',1)
  await form.view.get('form').trigger('submit')
  await flushPromises()
  expect(form.view.get('[role=alert]').text()).toContain(t('editor.requireGrant'))
  form.select('packageId').vm.$emit('update:modelValue','101')
  await flushPromises()
  expect(form.view.find('[role=alert]').exists()).toBe(false)
  form.view.unmount()
})
it('clears inapplicable menu inputs and excludes them from the request',async () => {
  useSessionStore().dicts.yes_no = [{value:'1',label:'Yes'}, {value:'2',label:'No'}]
  const {view,select} = await newForm('menus')
  const route = 'input[placeholder*="/example"]'
  select('menuType').vm.$emit('update:modelValue','ROUTE')
  await flushPromises()
  await view.get(route).setValue('/old')
  view.getComponent(MenuIconPicker).vm.$emit('update:modelValue','Grid')
  select('menuType').vm.$emit('update:modelValue','GROUP')
  await flushPromises()
  expect(view.find(route).exists()).toBe(false)
  expect(view.getComponent(MenuIconPicker).props('modelValue')).toBe('Grid')
  select('menuType').vm.$emit('update:modelValue','BUTTON')
  await flushPromises()
  expect(view.findComponent(MenuIconPicker).exists()).toBe(false)
  for (const field of ['visible','keepAlive','affixTab']) {
    expect(view.get('[data-field='+field+'] b').text()).toBe('*')
    expect(view.findAll('[data-field='+field+'] input[type=radio]')).toHaveLength(2)
    expect(view.find('[data-field='+field+'] .t-is-checked').exists()).toBe(false)
  }
  expect(payload('menus',{menuType:'ROUTE',keepAlive:true,affixTab:false})).toMatchObject({keepAlive:true,affixTab:false})
  const hidden = {routePath:'/old',component:'Page',icon:'Grid',visible:true}
  const body = payload('menus',{...hidden,menuType:'BUTTON'})
  expect(payload('menus',{...hidden,menuType:'BUTTON'},{visible:false,version:3})).toMatchObject({visible:false,version:3})
  expect(body.visible).toBe(true)
  for (const key of ['routePath','component','icon']) expect(body).not.toHaveProperty(key)
  select('menuType').vm.$emit('update:modelValue','ROUTE')
  await flushPromises()
  expect(view.get<HTMLInputElement>(route).element.value).toBe('')
  expect(view.getComponent(MenuIconPicker).props('modelValue')).toBeUndefined()
  expect(view.find('[data-field=visible] .t-is-checked').exists()).toBe(false)
  view.unmount()
})

it('keeps the primary position first without promoting another position on removal or clear',async () => {
  const {view,select} = await newForm('users')
  const primary = select('posId')
  const all = select('posIds')
  primary.vm.$emit('update:modelValue','8')
  await flushPromises()
  expect(all.props('modelValue')).toEqual(['8'])
  all.vm.$emit('update:modelValue',['8','9'])
  primary.vm.$emit('update:modelValue','9')
  await flushPromises()
  expect(all.props('modelValue')).toEqual(['9','8'])
  all.vm.$emit('update:modelValue',['8'])
  await flushPromises()
  expect(primary.props('modelValue')).toBeUndefined()
  primary.vm.$emit('update:modelValue','9')
  await flushPromises()
  primary.vm.$emit('update:modelValue',undefined)
  await flushPromises()
  expect(primary.props('modelValue')).toBeUndefined()
  expect(all.props('modelValue')).toEqual(['8'])
  view.unmount()
})

it('renders all six tag styles inside the dictionary picker', async () => {
  useSessionStore().dicts.dict_tag_type = ['default','primary','success','warning','danger','info'].map(value => ({value, label:t('dictionary.style.' + value)}))
  const {view,select} = await newForm('dict-items')
  const options = select('tagType')
  await openPopup(options.get('input'), () => options.findComponent(DictTag).exists())
  expect(options.findAllComponents(DictTag).map(o => o.props('listClass'))).toEqual(['default','primary','success','warning','danger','info'])
  view.unmount()
})
