import { MessagePlugin, InputNumber as TInputNumber } from 'tdesign-vue-next'
import * as dialogs from '../src/components/confirmAction'
import { tableColumn } from './controlQueries'
import { actionName, clickAction } from './rowActions'
import { afterEach, beforeEach, expect, expectTypeOf, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { request, type Row } from '../src/utils/apiClient'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import { endpointsFor, grantError, policyLabel, targetField, widensScope } from '../src/modules/openapi/api/governance'
import AppCatalog from '../src/modules/openapi/pages/AppCatalogPage.vue'
import AppKeys from '../src/modules/openapi/components/AppKeys.vue'
import EndpointGrants from '../src/modules/openapi/components/EndpointGrants.vue'
import OpenPolicies from '../src/modules/openapi/pages/OpenPoliciesPage.vue'
import CallRecords from '../src/modules/openapi/pages/CallRecordsPage.vue'
import type { paths } from '../src/types/v1.generated'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request:vi.fn(),
  readPaginationConfiguration: () => ({ defaultSize:20, maxSize:100, sizes:[20,50,100] }),
}))
const api = vi.mocked(request as (path:string, options?:Row) => Promise<unknown>)
const id = '1234567890123456789'
const page = (...items:Row[]) => ({ items, total:items.length, page:1, pageSize:20 })
const modal = { props:['modelValue'],template:'<div v-if="modelValue" class="modal"><slot/><slot name="footer"/></div>' }
const global = { stubs:{ TableRightToolbar:true, ListPagination:true, PageDialog:modal } }
const policy = {enabled:true, maintenance:false, version:4, recordMode:'SUMMARY',rateLimitPerMin:30}
const tenant = { realm:'TENANT',code:'orgs.read',supportsDepartments:true,policy }
const platform = { realm:'SYSTEM',code:'system.tenant.detail',supportsTenants:true,policy }
const options = [tenant,platform]
function login(isSystem:boolean,...permissions:string[]) {
  useSessionStore().current = { userId:'1',tenantId:isSystem?'0':id,isSuperAdmin:isSystem,tenant:{id:isSystem?'0':id},permissions } as Identity
}
async function click(view:VueWrapper, label:string) {
  await clickAction(view,label)
  await flushPromises()
}
async function save(view:VueWrapper) {
  await view.get('.modal form').trigger('submit')
  await flushPromises()
}
enableAutoUnmount(afterEach)
beforeEach(() => {
  setActivePinia(createPinia())
  localeState.code = 'en-US'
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

it('uses the explicit notice status filter and isolates scopes and target types by realm', () => {
  expectTypeOf<NonNullable<paths[`/api/v1/open/notices`]['get']['parameters']['query']>['status']>().toEqualTypeOf<string | undefined>()
  const localized = { ...tenant, description:t('openapi.organizations') }
  expect(endpointsFor(options,true,true)).toEqual([localized,platform])
  expect(endpointsFor([{...tenant,code:'users.read',description:'员工列表'}],false)[0].description).toBe(t('openapi.accounts'))
  expect(endpointsFor(options,true)).toEqual([platform])
  expect(endpointsFor(options,false,true)).toEqual([localized])
  expect(targetField(platform)).toBe('tenantIds')
  expect(targetField(tenant)).toBe('orgIds')
  expect(targetField({...platform,supportsTenants:false})).toBeUndefined()
  expect(policyLabel({...policy,maintenance:true})).toBe(t('wave.maintenance'))
  expect(policyLabel({...policy,enabled:false})).toBe(t('openapi.disabled'))
  const old = [{code:tenant.code,orgIds:[id]}]
  const data = {allowedScopes:[tenant.code],grants:old}
  expect(grantError(data,[tenant])).toBe('')
  expect(grantError(data,[platform])).toBe(t('wave.badScopes'))
  for (const orgIds of [[],Array(501).fill('1'),['0'],['9223372036854775808'],['1.0']]) {
    expect(grantError({...data,grants:[{code:tenant.code,orgIds}]},options)).toBe(t('wave.badTargets'))
  }
  expect(grantError({...data,grants:[{code:tenant.code,tenantIds:[id]}]},options)).toBe(t('wave.badScopes'))
  expect(widensScope(old,{...data,grants:[]})).toBe(true)
  expect(widensScope(old,{allowedScopes:[],grants:[]})).toBe(false)
})

it.each([
  ['zh-CN', '记录脱敏摘要', '仅元数据'],
  ['en-US', 'Redacted summaries', 'Metadata only'],
])('renders translated logging modes and empty cells in the %s endpoint table', async (locale, summary, metadata) => {
  localeState.code = locale
  login(false,'openapi.view')
  api.mockResolvedValue([
    {...tenant,payload:'READ'},
    {...tenant,code:'notices.write',payload:'WRITE',policy:{...policy,recordMode:'METADATA'}},
    {...tenant,code:'tenant.file.upload',payload:'UPLOAD',policy:{...policy,recordMode:null}},
    {...tenant,code:'tenant.file.download',payload:'BINARY',policy:{...policy,recordMode:''}},
    {...tenant,code:'tenant.employee.create',payload:'ISSUE',policy:null},
  ])
  const view = mount(OpenPolicies,{global,props:{catalog:true}})
  await flushPromises()
  const headers = view.findAll('.t-table thead th').map(cell => cell.text())
  const column = (key:string) => {
    const index = headers.indexOf(t(key))
    expect(index).toBeGreaterThanOrEqual(0)
    return view.findAll('.t-table tbody tr').map(row => row.findAll('td')[index].text())
  }
  expect(column('openapi.logMode')).toEqual([summary,metadata,'—','—','—'])
  const payloads = ['openapi.query','openapi.write','common.upload','common.download','space.initialPassword']
  expect(column('openapi.methodPath')).toEqual(payloads.map(key => expect.stringContaining(t('wave.payload') + ' ' + t(key))))
  expect(view.text()).not.toMatch(/\b(?:READ|WRITE|UPLOAD|BINARY|ISSUE)\b/)
})

it('only joins policies to endpoints in the authorized tenant directory', async () => {
  login(false,'openapi.view','settings.manage')
  const policies = [tenant.code,platform.code,'outside.catalog'].map(code => ({ ...policy, code }))
  api.mockImplementation(async path => path.endsWith('/endpoints') ? options : policies)
  const view = mount(OpenPolicies,{global})
  await flushPromises()
  expect(view.text()).toContain(tenant.code)
  expect(view.text()).not.toContain(platform.code)
  expect(view.text()).not.toContain('outside.catalog')
  expect(view.findAll('.row-status-switch')).toHaveLength(1)
})
it('does not expose policies when a tenant has no endpoint directory', async () => {
  login(false,'settings.manage')
  api.mockResolvedValue([{...policy,code:platform.code}])
  const view = mount(OpenPolicies,{global})
  await flushPromises()
  expect(view.text()).not.toContain(platform.code)
  expect(view.find('.row-status-switch').exists()).toBe(false)
})
it('loads both realms for platform settings, edits one versioned policy and keeps zero retries',async () => {
  login(true,'settings.manage','openapi.view')
  const defaults = {keyLifetimeDays:90, idempotencyMinutes:10, batchLimit:25, rateLimitPerMin:155, retryLimit:0,version:7}
  const description='Organization directory'
  const route='/services/organization/departments/authorizations/current'
  api.mockImplementation(async path => path.endsWith('/endpoints') ? [{...tenant,description,path:route},platform] : path.endsWith('/settings') ?
    [{...policy,code:tenant.code}] : defaults)
  const view = mount(OpenPolicies,{global})
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/open-api/endpoints',{signal:expect.any(AbortSignal),query:{allRealms:true}})
  expect(view.text()).toContain(platform.code)
  expect(view.text()).toContain(t('wave.summaryMode'))
  expect(view.get('tbody .wrap-anywhere.whitespace-normal').text()).toContain(route)
  await click(view,t('common.edit'))
  expect(view.getComponent({name:'DynamicFormDialog'}).props('title')).toBe(t('wave.policy') + ' · ' + description)
  expect(view.get('.modal').text()).toContain(tenant.code)
  view.getComponent(TInputNumber).vm.$emit('update:modelValue',null)
  await save(view)
  expect(api).toHaveBeenCalledWith('/open-api/settings/orgs.read',{method:'PUT',body:{...policy,rateLimitPerMin:null}})
  await click(view,t('wave.apiDefaults'))
  await save(view)
  expect(api).toHaveBeenCalledWith('/open-api/defaults',{method:'PUT',body:defaults})
})
it('refreshes both the effective defaults and the endpoint list after company reset',async () => {
  login(false,'settings.manage','openapi.view')
  const initial = {keyLifetimeDays:90, idempotencyMinutes:10, batchLimit:25, rateLimitPerMin:155, retryLimit:0,version:7}
  api.mockImplementation(async path => {
    if (path.endsWith('/endpoints')) return [tenant]
    if (path.endsWith('/settings')) return [{ ...policy,code:tenant.code }]
    if (path.endsWith('/defaults/reset')) return { ...initial,version:8,rateLimitPerMin:80,isOverridden:false,canReset:false }
    return { ...initial,isOverridden:true,canReset:true }
  })
  const view = mount(OpenPolicies,{global})
  await flushPromises()
  await click(view,t('wave.apiDefaults'))
  const reset = () => view.get('.modal .inline-actions button')
  await reset().trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/open-api/defaults/reset',{method:'POST'})
  expect(reset().attributes('disabled')).toBeDefined()
  expect(view.getComponent({name:'DynamicFormDialog'}).props('modelValue')).toMatchObject({version:8,rateLimitPerMin:80})
  expect(api.mock.calls.filter(([url]) => url === '/open-api/settings')).toHaveLength(2)
})
it('switches an endpoint without clearing maintenance, quota or logging policy',async () => {
  login(true,'settings.manage')
  api.mockResolvedValue([{...policy,maintenance:true,code:tenant.code}])
  const view = mount(OpenPolicies,{global})
  await flushPromises()
  await view.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/open-api/settings/orgs.read',{method:'PUT',body:{
    ...policy,maintenance:true,enabled:false,
  }})
  expect(view.text()).toContain(t('wave.maintenance'))
})
it('switches an app using the full scope restrictions without echoing secrets',async () => {
  login(false,'openapi.manage')
  const app = { id,name:'Office',version:3,status:1,allowedScopes:[tenant.code],rateLimitPerMin:90 }
  const grants = [{code:tenant.code,orgIds:['123']}]
  api.mockImplementation(async path => path === '/open-api/apps' ? page(app) : {...app,grants,appSecret:'masked'})
  const view = mount(AppCatalog,{global})
  await flushPromises()
  await view.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/open-api/apps/'+id,{method:'PUT',body:{
    name:app.name,version:3,status:2,allowedScopes:app.allowedScopes,rateLimitPerMin:90,grants,
  }})
})
it('allows platform management by code without requesting the protected directory',async () => {
  login(true,'settings.manage')
  api.mockResolvedValue([{...policy,code:tenant.code}])
  const view = mount(OpenPolicies,{global})
  await flushPromises()
  expect(api.mock.calls.map(c => c[0])).toEqual(['/open-api/settings'])
  expect(view.text()).toContain(tenant.code)
  await click(view,t('common.edit'))
  await save(view)
  expect(api).toHaveBeenCalledWith('/open-api/settings/orgs.read',{method:'PUT',body:policy})
})
it('keeps tenant catalog read only and never requests platform options',async () => {
  login(false,'openapi.view','settings.manage')
  api.mockResolvedValue(options)
  const view = mount(OpenPolicies,{global,props:{catalog:true}})
  await flushPromises()
  expect(api.mock.calls).toEqual([['/open-api/endpoints',{signal:expect.any(AbortSignal),query:undefined}]])
  expect(view.text()).toContain(tenant.code)
  expect(view.text()).not.toContain(platform.code)
  expect(view.find('.row-status-switch').exists()).toBe(false)
  expect(view.findAll('button').some(b => actionName(b) === t('common.edit'))).toBe(false)
})
it('masks restricted department IDs without asking for elevated lookup rights',async () => {
  login(false,'openapi.view')
  const app = {id:'12',name:'test',status:1,allowedScopes:[tenant.code],grants:[{code:tenant.code,orgIds:[id]}]}
  api.mockResolvedValueOnce(page(app)).mockResolvedValueOnce(options).mockResolvedValueOnce(app)
  const view = mount(AppCatalog,{global})
  await flushPromises()
  await click(view,t('common.detail'))
  expect(view.get('.modal').text()).not.toContain(id)
  expect(view.get('.modal').text()).toContain(t('wave.orgRange') + ' · —')
  expect(view.findAll('button').some(b => actionName(b) === t('common.edit'))).toBe(false)
  expect(api.mock.calls.map(c => c[0])).toEqual(['/open-api/apps','/open-api/endpoints','/open-api/apps/12'])
})

it('issues a parallel key, rotates with grace and revokes only the confirmed key',async () => {
  login(false,'openapi.view','openapi.manage')
  const original = {id:'100', keyLabel:'Production key', isPrimary:true}
  const parallel = {id:'200',isPrimary:false}
  const expiresAt = '2099-01-01T00:00:00Z'
  const keys = [original,parallel]
  api.mockImplementation(async (path,opts) => {
    if (opts?.method !== 'POST') return keys
    if (path.endsWith('/keys')) return {key:parallel,appSecret:'one-time'}
    if (path.endsWith('/rotate-secret')) {
      return {defaultKeyId:'300',appSecret:'rotated'}
    }
  })
  const view = mount(AppKeys,{global,props:{app:{id,name:'Sample'}}})
  const root = '/open-api/apps/' + id
  await flushPromises()
  expect(view.text()).toContain('Production key')
  expect(view.get('tbody .t-tag--success.t-tag--light-outline').text()).toBe(t('wave.primaryKey'))
  expect(view.get('tbody .t-tag--primary.t-tag--light-outline[data-tone=info]').text()).toBe(t('wave.secondary'))
  await click(view,t('wave.keyIssue'))
  await save(view)
  expect(api).toHaveBeenCalledWith(root+'/keys',{method:'POST',body:{}})
  expect(view.emitted('issued')).toEqual([['one-time','200']])
  await click(view,t('integrations.rotate'))
  view.getComponent(TInputNumber).vm.$emit('update:modelValue',15)
  api.mockResolvedValueOnce({defaultKeyId:'300',appSecret:'rotated'})
    .mockResolvedValueOnce([{...original,isPrimary:false,expiresAt},parallel,{id:'300',isPrimary:true}])
  await save(view)
  expect(api).toHaveBeenCalledWith(root+'/rotate-secret',{method:'POST',query:{graceMinutes:15}})
  expect(view.text()).toContain('Previous primary key valid until')
  expect(view.text()).not.toContain('one-time')
  expect(view.text()).not.toContain('rotated')
  expect(view.emitted('issued')?.[1]).toEqual(['rotated','300'])
  vi.mocked(dialogs.confirmAction).mockRejectedValueOnce('cancel')
  await click(view,t('wave.revoke'))
  expect(api.mock.calls.some(([path]) => path.endsWith('/revoke'))).toBe(false)
  await click(view,t('wave.revoke'))
  expect(api.mock.calls.filter(([path]) => path.endsWith('/revoke'))).toEqual([[root+'/keys/100/revoke',{method:'POST'}]])
})
it('opens redacted batch details, follows an original attempt and traces it in the tenant audit log',async () => {
  login(false,'openapi.view','audit.view')
  useSessionStore().dicts.yes_no = [{value:'1',label:'Used again'},{value:'0',label:'Not reused'}]
  const first = {id:'11',attempt:1,reused:false,requestId:id,traceId:'trace-1',statusCode:200,requestSummary:'masked'}
  const retry = {...first,id:'12',attempt:2,reused:true,batchCount:1,traceId:'trace-2',requestSummary:'<img src=x>'}
  const base = '/open-api/calls/'
  api.mockImplementation(async (path) => {
    if (path.endsWith('/items')) return page({id:'8',itemNo:1,resourceId:'resource-7',resourceName:'Sales order',statusCode:200})
    if (path.endsWith('/attempts')) return page(first,retry)
    if (path === base+'12') return retry
    if (path === base+'11') return first
    if (path.includes('correlations')) return {logs:[],calls:[]}
    return page(retry)
  })
  const view = mount(CallRecords,{global})
  await flushPromises()
  expect(view.get('form.toolbar .filter-actions').findAll('button').map(button=>button.text()))
    .toEqual([t('common.search'),t('common.reset')])
  expect(view.get('tbody .boolean-tag.t-tag--primary.t-tag--light-outline:not(.t-size-s)').text()).toBe('Used again')
  const trace = tableColumn(view, 'traceId')
  expect(Number(trace.minWidth)).toBeGreaterThanOrEqual(400)
  expect(trace.ellipsis).toBeTruthy()
  await click(view,t('wave.batches'))
  expect(api).toHaveBeenCalledWith('/open-api/batches',expect.anything())
  await click(view,t('common.detail'))
  expect(view.get('.modal').text()).toContain('<img src=x>')
  expect(view.find('.modal img').exists()).toBe(false)
  expect(view.text()).toContain(t('openapi.reuse'))
  expect(view.text()).not.toContain('resource-7')
  await view.get('.modal').findAll('.t-tabs__nav-item').find(tab=>tab.text()===t('openapi.batch'))!.trigger('click')
  await flushPromises()
  expect(view.text()).toContain('Sales order')
  expect(api).toHaveBeenCalledWith(base+'12/items',expect.anything())
  expect(view.text()).not.toContain('resource-7')
  await view.get('.modal').findAll('.t-tabs__nav-item').find(tab=>tab.text()===t('wave.attemptHistory'))!.trigger('click')
  await flushPromises()
  expect(view.get('.modal tbody .boolean-tag.t-tag--default.t-tag--light-outline:not(.t-size-s)').text()).toBe(t('common.no'))
  expect(view.get('.modal tbody .boolean-tag.t-tag--primary.t-tag--light-outline:not(.t-size-s)').text()).toBe(t('common.yes'))
  await click(view,t('openapi.original'))
  expect(view.text()).toContain('masked')
  expect(view.text()).not.toContain('resource-7')
  await click(view,'trace-1')
  expect(api).toHaveBeenCalledWith('/audit/correlations/trace-1')
})

it('requires explicit confirmation before removing a department restriction on an active scope',async () => {
  login(false,'openapi.view','openapi.manage','dept.view')
  const app = {id:'12',name:'test',version:2,status:1,rateLimitPerMin:60,allowedScopes:[tenant.code],grants:[{code:tenant.code,orgIds:[id]}]}
  api.mockResolvedValueOnce(page(app)).mockResolvedValueOnce(options).mockResolvedValueOnce(app)
    .mockResolvedValueOnce([{id,name:'Delivery',status:1}]).mockResolvedValueOnce(app).mockResolvedValueOnce(page(app))
  const view = mount(AppCatalog,{global})
  await flushPromises()
  await click(view,t('common.edit'))
  expect(view.get('.selected-interfaces').text()).toContain('Delivery')
  expect(view.get('.selected-interfaces').text()).not.toContain(id)
  await view.get('.selected-interfaces input[type="checkbox"]').setValue(false)
  vi.mocked(dialogs.confirmAction).mockRejectedValueOnce('cancel')
  await save(view)
  expect(dialogs.confirmAction).toHaveBeenCalledWith(t('wave.grantWarning'),expect.anything(),expect.anything())
  expect(api.mock.calls.some(([,opts]) => opts?.method === 'PUT')).toBe(false)
  await save(view)
  expect(api).toHaveBeenCalledWith('/open-api/apps/12',{method:'PUT',body:expect.objectContaining({
    grants:[],allowedScopes:[tenant.code],version:2,
  })})
})

it('quick rotation reads the actual expiry of the old primary instead of estimating it',async () => {
  login(true,'openapi.view','openapi.manage')
  api.mockResolvedValueOnce({defaultKeyId:'305',appSecret:'temporary'})
    .mockResolvedValueOnce([{id:'211',expiresAt:'2099-04-09T00:00:00Z'},{id:'305',isPrimary:true}])
  const view = mount(AppKeys,{global,props:{app:{id,defaultKeyId:'211',name:'Sample'},rotate:true}})
  view.getComponent(TInputNumber).vm.$emit('update:modelValue',20)
  await save(view)
  expect(view.text()).toContain('Previous primary key valid until')
  expect(view.text()).toContain('2099')
  expect(view.text()).not.toContain('temporary')
  expect(view.emitted('close')).toBeUndefined()
})

it.each([true,false])('keeps unresolved grant IDs private without directory access (read-only %s)',async readonly=>{
  login(false,'openapi.view','openapi.manage')
  const grant={code:tenant.code,orgIds:[id]}
  const view=mount(EndpointGrants,{global,props:{
    endpoints:[{...tenant,description:'Read teams'}],scopes:[tenant.code],modelValue:[grant],readonly,
  }})
  await flushPromises()
  expect(api).not.toHaveBeenCalled()
  expect(view.findAll('tbody tr')).toHaveLength(1)
  expect(view.text()).toContain('Read teams')
  expect(view.text()).not.toContain(id)
  expect(view.findAll('[title]').some(node=>node.attributes('title')?.includes(id))).toBe(false)
  if (readonly) expect(view.get('tbody td:last-child').text()).toContain('—')
  else expect(view.get('input[type="checkbox"]').attributes('disabled')).toBeDefined()
  expect(view.emitted('update:modelValue')).toBeUndefined()
  expect(grant.orgIds).toEqual([id])
})
