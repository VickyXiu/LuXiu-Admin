import { MessagePlugin } from 'tdesign-vue-next'
import * as dialogs from '../src/components/confirmAction'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import { tableColumn, selectOptions } from './controlQueries'
import { chooseFormat, actionName, clickAction } from './rowActions'
import { afterEach, beforeEach, expect, expectTypeOf, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import ListPagination from '../src/components/ListPagination.vue'
import FileDetails from '../src/modules/file/components/FileDetails.vue'
import FileTrash from '../src/modules/file/components/FileTrash.vue'
import { validateUpload, useUploadPolicy } from '../src/modules/file/composables/useUploadPolicy'
import { ApiError, displayError, request, saveBlob, type Row } from '../src/utils/apiClient'
import { useSessionStore, type Identity, type Menu } from '../src/modules/tenancy/composables/sessionStore'
import { contextMenu } from '../src/layout/contextMenu'
import { adminRoutes } from '../src/router/adminRouteRegistry'
import { bundleTerms, matchesTerm } from '../src/modules/configuration/model/bundleTerms'
import BundleEditor from '../src/modules/configuration/components/BundleEditor.vue'
import SettingsOptions from '../src/modules/configuration/components/SettingsOptions.vue'
import { reminderDays, formFields, initialForm, inputBody, labelKey, options, parameterGroupLabel, parameterValueLabel, resources, type Resource } from '../src/modules/configuration/model/settings'
import SettingsPage from '../src/modules/configuration/pages/SettingsPage.vue'
import ImportCsvDialog from '../src/modules/organization/components/ImportCsvDialog.vue'
import { useContentTranslations } from '../src/modules/configuration/composables/useContentTranslations'
import { activeLanguages, applyLanguage, loadLanguages } from '../src/modules/configuration/composables/activeLanguagesStore'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import { defaultTexts, translatableErrors } from '../src/modules/configuration/model/localeTexts'
import type { paths } from '../src/types/v1.generated'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(), saveBlob: vi.fn(),
  collectPaginatedItems: async (get: (p: number, size: number) => Promise<{ items: unknown[] }>) => (await get(1, 100)).items,
  readPaginationConfiguration: () => ({ defaultSize: 20, maxSize: 100, sizes: [20,50,100] }),
}))
const api = vi.mocked(request as (path: string, options?: Row) => Promise<unknown>)
const id = '987654321234567890'
const global = { stubs: { ListPagination: true, TableRightToolbar: true,
  PageDialog: { template: '<div><slot/><slot name="footer"/></div>' } } }
const page = (...items: Row[]) => ({ items, total: items.length, page: 1, pageSize: 20 })
function button(view: VueWrapper, key: string) {
  const target = view.findAll('button').find(el => actionName(el) === t(key))
  if (!target) throw new Error(key + ' missing from ' + view.text())
  return target
}
async function choose(view: VueWrapper, name: string) {
  const input = view.get('input[type=file]')
  const file = new File(['test'], name)
  Object.defineProperty(input.element, 'files', { value: [file], configurable: true })
  await input.trigger('change')
  return file
}
const original = activeLanguages.value
it('never adds providers to a partial or empty dictionary and uses the dictionary default', () => {
  const providers = [{value:'S3',label:'Bucket'},{value:'OSS',label:'Cloud',isDefault:true}]
  const dicts = {storage_provider:providers}
  expect(options('provider',[],dicts)).toEqual([{value:'S3',label:'Bucket'},{value:'OSS',label:'Cloud'}])
  expect(initialForm('storage-configs',undefined,dicts).provider).toBe('OSS')
  expect(initialForm('storage-configs',undefined,{storage_provider:providers.slice(0,1)}).provider).toBeUndefined()
  expect(options('provider',[],{storage_provider:[]})).toEqual([])
  expect(options('provider')).toEqual([])
  expect(initialForm('storage-configs').provider).toBeUndefined()
})
it('keeps language and parameter choices unset without an explicit active dictionary default', () => {
  const dicts = {
    language_direction: [
      {value:'RTL',label:' Right to left '}, {value:'LTR',label:'Left to right',isDefault:true,status:2},
    ],
    parameter_value_type:[{value:'STRING',label:'Text'}],
    common_status:[{value:'1',label:'Active'}],
    yes_no:[{value:'2',label:'No'}],
  }
  expect(options('direction',[],dicts)).toEqual([{value:'RTL',label:'Right to left'}])
  expect(options('valueType',[],dicts)).toEqual([{value:'STRING',label:'Text'}])
  expect(options('valueType')).toEqual([])
  expect(options('direction')).toEqual([])
  expect(initialForm('languages',undefined,dicts)).toMatchObject({direction:undefined,active:undefined,isDefault:undefined})
  expect(initialForm('parameters',undefined,dicts)).toMatchObject({valueType:undefined,isTenantOverridable:undefined,isSecret:undefined})
  expect(initialForm('storage-configs',undefined,dicts)).toMatchObject({status:undefined,pathStyle:undefined,isDefault:undefined})
})

it('uses only the tenant storage dictionaries in filters and forms and saves the selected code', async () => {
  const dicts = {
    common_status:[{value:'2',label:'Paused'},{value:'1',label:'Available'}],
    storage_provider:['LOCAL','OSS','MINIO','S3','TENCENT_COS'].map(value=>({value,label:'Engine '+value})),
    yes_no:[{value:'2',label:'Nein'},{value:'1',label:'Ja'}],
  }
  useSessionStore().dicts = dicts
  const row = {id, provider:'OSS', status:2, version:4}
  const model = initialForm('storage-configs',row)
  expect(model.provider).toBe('OSS')
  expect(inputBody('storage-configs', model, row).provider).toBe('OSS')
  const fields = formFields('storage-configs',model,row,[],dicts)
  const choices = (key:string) => fields.find(field=>field.key===key)?.options
  expect(choices('provider')?.map(item=>item.value)).toEqual(['LOCAL','OSS','MINIO','S3','TENCENT_COS'])
  expect(choices('status')).toEqual([{value:2,label:'Paused'},{value:1,label:'Available'}])
  expect(options('active',[],dicts)).toEqual([{value:false,label:'Paused'},{value:true,label:'Available'}])
  const flag = formFields('parameters',{}, {valueType:'BOOLEAN'},[],dicts).find(f=>f.key==='defaultValue')
  expect(flag?.options).toEqual([{value:'false',label:'Nein'},{value:'true',label:'Ja'}])
  api.mockResolvedValue(page(row))
  const view = mount(SettingsPage,{global,props:{resource:'storage-configs'}})
  await flushPromises()
  const filters = view.findAllComponents(AdaptiveSelect).filter(select=>select.element.closest('.toolbar'))
  for (const [i, key] of ['provider','status'].entries()) {
    expect(selectOptions(filters[i]).map(({value,label})=>({value,label}))).toEqual(choices(key))
  }
  expect(view.text()).toContain('Engine OSS')
  expect(view.get('.row-status-switch').attributes('title')).toBe('Paused')
  view.unmount()
})
enableAutoUnmount(afterEach)
beforeEach(() => {
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  setActivePinia(createPinia())
  useSessionStore().dicts = {
    import_mode:[{value:'CREATE_ONLY',label:'Create'},{value:'UPSERT',label:'Update and create'}],
    language_direction:[{value:'LTR',label:'Left to right'},{value:'RTL',label:'Right to left'}],
    common_status:[{value:'1',label:'Enabled'},{value:'2',label:'Disabled'}],
    parameter_value_type:[{value:'STRING',label:'Text'},{value:'NUMBER',label:'Number'},{value:'BOOLEAN',label:'Boolean'}],
    yes_no:[{value:'1',label:'Yes'},{value:'2',label:'No'}],
    translation_target:[{value:'SysMenu',label:'Menu'},{value:'SysDictType',label:'Dictionary'},{value:'SysDictData',label:'Dictionary item label'},{value:'SysErrorCode',label:'Error'},{value:'custom',label:'Custom'}],
  }
  useSessionStore().current = { userId: '1', tenantId:'0',isSuperAdmin:true,tenant:{id:'0'},
    directPermissions:['file.view','file.manage'], permissions: ['languages.manage','settings.manage','file.view','file.manage','settings.manage'] } as Identity
  localeState.code = 'en-US'
  api.mockReset()
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => {
  activeLanguages.value = original
  applyLanguage('zh-CN')
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

type Keys<S extends string> = S extends `${infer A} ${infer B}` ? A | Keys<B> : S
type Input<R extends Resource> = R extends 'files' ? NonNullable<paths[`/api/v1/files/upload`]['post']['requestBody']>['content']['multipart/form-data'] :
  R extends Exclude<Resource,'files'> ?
    NonNullable<paths[`/api/v1/${R}`]['post']['requestBody']>['content']['application/json'] | NonNullable<paths[`/api/v1/${R}/{id}`]['put']['requestBody']>['content']['application/json'] : never
type ExtraFields = { [R in Resource]: Exclude<Keys<typeof resources[R]['fields']>, keyof Input<R>> }[Resource]
it('uses the six registered routes with their permissions, localized labels and OpenAPI fields', () => {
  expectTypeOf<ExtraFields>().toBeNever()
  expectTypeOf<paths[`/api/v1/files/{id}/download`]['get']['responses'][200]['content']['application/octet-stream']>().toEqualTypeOf<Blob>()
  for (const [resource, config] of Object.entries(resources)) {
    const route = adminRoutes.find(r => r.meta?.titleKey === config.title)!
    expect(route.props).toEqual({ resource })
    if (resource === 'files') expect(route.meta?.anyPermission).toEqual(['file.view','file.manage','file.upload','file.download','file.delete','file.restore','file.purge','file.transfer'])
    else if (['parameters','storage-configs'].includes(resource)) expect(route.meta?.anyPermission).toEqual(['settings.view','settings.manage'])
    else expect(route.meta?.permission).toBe('languages.manage')
    for (const field of [config.columns,config.fields,config.filters].join(' ').split(' ')) {
      expect(defaultTexts[labelKey(field)], field).toBeTruthy()
    }
  }
})
it('uses a matching server error translation and re-localizes when the language changes', () => {
  const error = new ApiError(409, { code: 'DUPLICATE', message: 'Use another key' }, null, 'en-US')
  expect(error.message).toBe('Use another key')
  expect(displayError(error)).toBe('Use another key')
  localeState.code = 'zh-CN'
  expect(displayError(error)).toBe(t('error.DUPLICATE'))
})
it('selects an enabled language, reloads both caches and honors the menu translation flag', async () => {
  api.mockResolvedValueOnce([{ code:'ar', name:'Arabic', direction:'RTL' }])
  await loadLanguages()
  expect(localeState.code).toBe('ar')
  expect(document.documentElement.dir).toBe('rtl')
  const menu = { title: 'Custom', titleKey: 'storage.title', hasCustomTranslation: true, visible: true,
    menuType: 'ROUTE', superAdminOnly:true, routePath: '/storage-configs' } as Menu
  const store = useSessionStore()
  api.mockResolvedValueOnce([menu]).mockResolvedValueOnce({ a: [{ label: 'Updated', value: '1' }] })
  await store.reloadTranslations()
  expect(contextMenu(store.menus, true, store.allowed)[0].label).toBe('Custom')
  expect(store.dicts.a[0].label).toBe('Updated')
  expect(api.mock.calls.map(([path]) => path)).toEqual(['/languages/active','/menus/my','/dicts/all'])
})
it.each([
  ['menus','SYSTEM','SysMenu','title'], ['dict-types','SYSTEM','SysDictType','name'],
  ['dict-items','SYSTEM','SysDictData','label'], ['dict-items','TENANT','SysDictData','label'],
])('saves only changed translations, including clearing %s %s', async (resource, ownerScope, entityName, fieldName) => {
  api.mockResolvedValueOnce(page({ code:'en-US', name:'English' }, { code:'zh-CN', name:'Chinese' }))
    .mockResolvedValueOnce(page({ langCode:'en-US', content:'Old' })).mockResolvedValueOnce([])
  const editor = useContentTranslations(resource)
  const row = {id,ownerScope,builtIn:true,[fieldName]:'Source'}
  editor.reset(row)
  await editor.load()
  expect(editor.values['en-US']).toBe('Old')
  editor.values['en-US']=''
  await editor.persist(async()=>row)
  expect(api).toHaveBeenCalledWith('/lang-texts/batch', { method:'PUT', body: { entityName, fieldName, entityId:id, translations:[{ langCode:'en-US',content:'' }] } })
  expect(editor.dirty).toBe(false)
})
it('never repopulates secrets, omits unchanged values and drops remote fields for local storage', () => {
  for (const resource of ['parameters','storage-configs'] as const) {
    const row = { id, version:4, isSecret:true, defaultValue:'******', effectiveValue:'******', provider:'S3',
      accessKey:'******', secretKey:'******', hasCredentials:true }
    const form = initialForm(resource, row)
    expect(JSON.stringify(form)).not.toContain('******')
    const body = inputBody(resource, form, row)
    expect(body.version).toBe(4)
    for (const key of ['defaultValue','value','secretKey','accessKey']) expect(body).not.toHaveProperty(key)
  }
  const local = { provider:'LOCAL', accessKey:'not-for-local', endpoint:'https://example.org' }
  expect(inputBody('storage-configs', local)).not.toHaveProperty('accessKey')
  expect(formFields('storage-configs', local).some(f => f.key === 'endpoint')).toBe(false)
})
const language = { id, code:'fr-FR', name:'Français', active:true, builtIn:true, isDefault:false,
  direction:'LTR', weekStart:1, decimalPoint:',', grouping:'3', version:7 }
it('keeps storage credentials out of the versioned switch request', async () => {
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  const settings = { code:'archive',name:'Archive',provider:'OSS',bucket:'archive',endpoint:'https://example.org',
    pathStyle:false, isDefault:false, version:6 }
  api.mockResolvedValue(page({...settings, id, status:2, accessKey:'hidden', secretKey:'******'}))
  const view = mount(SettingsPage,{ global,props:{resource:'storage-configs'} })
  try {
    await flushPromises()
    await view.get('.row-status-switch').trigger('click')
    await flushPromises()
    const body = api.mock.calls.find(([,o]) => o?.method === 'PUT')?.[1]?.body
    expect(body).toMatchObject({...settings,status:1})
    expect(body).not.toHaveProperty('accessKey')
    expect(body).not.toHaveProperty('secretKey')
  } finally { view.unmount(); MessagePlugin.closeAll() }
})
it('keeps the language switch controlled through confirmation, cancellation, failure and version refresh', async () => {
  const confirm = vi.spyOn(dialogs, 'confirmAction').mockRejectedValueOnce('cancel')
    .mockResolvedValue(undefined)
  const success = vi.spyOn(MessagePlugin,'success')
  vi.spyOn(MessagePlugin,'error')
  let finish!: () => void
  let row = language
  let attempts = 0
  api.mockImplementation(async (url, opts) => {
    if (url === '/languages') return page(row)
    if (url === '/languages/active') return original
    if (opts?.method === 'PUT') {
      if (++attempts === 1) throw new Error('Rejected')
      await new Promise<void>(resolve => { finish = resolve })
      row = { ...row, active:opts.body.active, version:row.version + 1 }
    }
    return {}
  })
  const refresh = vi.spyOn(useSessionStore(), 'reloadTranslations').mockResolvedValue(undefined)
  const view = mount(SettingsPage, {global, props:{resource:'languages'}})
  const control = () => view.get('.row-status-switch')
  const click = async () => { await control().trigger('click'); await flushPromises() }
  try {
    await flushPromises()
    expect(control().classes()).toContain('t-is-checked')
    await click()
    expect(attempts).toBe(0)
    await click()
    expect(attempts).toBe(1)
    expect(control().classes()).toContain('t-is-checked')
    expect(success).not.toHaveBeenCalled()
    await click()
    expect(control().classes().includes('t-is-loading')).toBe(true)
    expect(control().classes()).toContain('t-is-checked')
    await click()
    expect(confirm).toHaveBeenCalledTimes(3)
    expect(attempts).toBe(2)
    finish()
    await flushPromises()
    expect(control().classes()).not.toContain('t-is-checked')
    expect(control().classes().includes('t-is-loading')).toBe(false)
    expect(api).toHaveBeenCalledWith('/languages/'+id,{method:'PUT',body:expect.objectContaining({
      code:'fr-FR', active:false, version:7, isDefault:false, direction:'LTR', weekStart:1, decimalPoint:',',
    })})
    expect(success).toHaveBeenCalledOnce()
    expect(refresh).toHaveBeenCalledOnce()
    await click()
    expect(api).toHaveBeenLastCalledWith('/languages/'+id,{ method:'PUT',body:expect.objectContaining({active:true, version:8}) })
    finish()
    await flushPromises()
  } finally { view.unmount(); MessagePlugin.closeAll() }
})
it.each(['languages','storage-configs'] as const)('protects default %s and shows tags to viewers', async resource => {
  const confirm = vi.spyOn(dialogs, 'confirmAction')
  api.mockResolvedValue(page({ ...language, status:1, isDefault:true }))
  const view = mount(SettingsPage, {global, props:{resource}})
  try {
    await flushPromises()
    expect(view.get('.row-status-switch').classes()).toContain('t-is-disabled')
    await view.get('.row-status-switch').trigger('click')
    expect(confirm).not.toHaveBeenCalled()
    useSessionStore().current = { userId:'1', tenantId:'0',isSuperAdmin:true,tenant:{id:'0'}, permissions:['languages.view','settings.view'] } as Identity
    await flushPromises()
    expect(view.find('.row-status-switch').exists()).toBe(false)
    expect(view.get('.t-table tbody .t-tag').text()).toBe(t('status.ENABLED'))
    expect(api.mock.calls.some(([,options]) => options?.method === 'PUT')).toBe(false)
  } finally { view.unmount() }
})
it('saves languages and refreshes the active language list, menu and dictionary', async () => {
  const { language_direction, common_status, yes_no } = useSessionStore().dicts
  language_direction[0].isDefault = true
  common_status[0].isDefault = true
  yes_no[1].isDefault = true
  api.mockResolvedValueOnce(page()).mockResolvedValueOnce({}).mockResolvedValueOnce(page())
    .mockResolvedValueOnce(original).mockResolvedValueOnce([]).mockResolvedValueOnce({})
  const view = mount(SettingsPage, { global, props: { resource:'languages' } })
  await flushPromises()
  await button(view,'common.add').trigger('click')
  await view.get('.form-grid input[aria-label="Code"]').setValue('fr-FR')
  await view.get('.form-grid input[aria-label="Name"]').setValue('Français')
  view.getComponent({name:'TInputNumber'}).vm.$emit('update:modelValue',1)
  await flushPromises()
  await view.get('.form-grid').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[1]).toEqual(['/languages', { method:'POST', body:expect.objectContaining({
    code:'fr-FR', name:'Français', active:true, direction:'LTR', weekStart:1,
  }) }])
  expect(api.mock.calls.slice(2).map(([url]) => url)).toEqual(['/languages','/languages/active','/menus/my','/dicts/all'])
  expect(localeState.code).toBe('en-US')
  view.unmount()
})
it('edits a translated error message without coercing zero or dropping the version', async () => {
  const row = { id, entityId:'0', entityName:'SysErrorCode', fieldName:'DUPLICATE', langCode:'en-US', content:'Old', version:4 }
  api.mockResolvedValueOnce(page(...original)).mockResolvedValueOnce({version:1,texts:{}}).mockResolvedValueOnce({version:1,texts:{}}).mockResolvedValueOnce(page(row))
    .mockResolvedValueOnce(row).mockResolvedValueOnce([]).mockResolvedValueOnce({}).mockResolvedValueOnce(page()).mockResolvedValueOnce([]).mockResolvedValueOnce({})
  const view = mount(SettingsPage, { global, props: { resource:'lang-texts' } })
  await flushPromises()
  await button(view,'bundle.business').trigger('click')
  await flushPromises()
  await button(view,'common.edit').trigger('click')
  await flushPromises()
  await view.get('textarea').setValue('Updated')
  await view.get('.form-grid').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/lang-texts/' + id, { method:'PUT', body:{
    entityId:'0', entityName:'SysErrorCode', fieldName:'DUPLICATE', langCode:'en-US', content:'Updated', version:4,
  } })
  view.unmount()
})
it('keeps tenant values read-only without settings.manage and hides file mutations without file.manage', async () => {
  useSessionStore().current = { userId:'1',tenant:{ id },permissions:['settings.view','file.view'],directPermissions:['file.view'] } as Identity
  for (const resource of ['parameters','files'] as const) {
    api.mockResolvedValueOnce(page({ id, code:'site.name', name:'Site', originalName:'record.csv', sizeBytes:12, isOverridden:true }))
    const view = mount(SettingsPage, { global, props: { resource } })
    await flushPromises()
    const buttons = view.findAll('button').map(actionName)
    for (const key of ['common.edit','dashboard.reset','files.add','common.delete']) expect(buttons).not.toContain(t(key))
    if (resource === 'files') expect(buttons).toContain(t('common.download'))
    view.unmount()
  }
})
it.each([true,false])('localizes the region group and never resubmits a masked Amap key (platform=%s)', async isSystem => {
  Object.assign(useSessionStore().current!, {tenantId:isSystem?'0':id,isSuperAdmin:isSystem,tenant:{id:isSystem?'0':id}})
  const row = {id, name:'Amap key',isTenantOverridable:true,code:'region.amap_key',groupCode:'region',isSecret:true,hasSecretValue:true,
    defaultValue:'******',valueType:'STRING',builtIn:true,version:2}
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce(row)
  const view = mount(SettingsPage, {global,props:{resource:'parameters'}})
  await flushPromises()
  expect(view.text()).toContain(t('regions.group'))
  expect(view.text()).toContain(t('parameters.configured'))
  expect(view.text()).not.toContain('******')
  await button(view,'common.edit').trigger('click')
  await flushPromises()
  expect(view.get<HTMLInputElement>('.form-grid input[type=password]').element.value).toBe('')
  const form = initialForm('parameters',row)
  expect(inputBody('parameters',form,row)).not.toHaveProperty('defaultValue')
  const field = formFields('parameters',form,row).find(f => f.key==='defaultValue')!
  expect(field.validate!('bad key')).toBe(t('regions.keyFormat'))
  expect(inputBody('parameters',{...form,defaultValue:'replacement'},row).defaultValue).toBe('replacement')
  view.unmount()
})
it.each(['离线人机校验（ALTCHA）', 'Offline verification (ALTCHA)'])('shows the full parameter default without an ellipsis: %s', async label => {
  Object.assign(useSessionStore().current!, {tenantId:'0',isSuperAdmin:true,tenant:{id:'0'}})
  api.mockResolvedValueOnce(page({ id, name:'Captcha', code:'captcha.mode', groupCode:'auth', valueType:'STRING',
    allowedValues:['ALTCHA'], optionLabels:{ ALTCHA:label }, defaultValue:'ALTCHA', builtIn:true, version:1 }))
  const view = mount(SettingsPage, { global, props:{ resource:'parameters' } })
  await flushPromises()
  expect(tableColumn(view,'defaultValue').ellipsis).toBe(false)
  const cell = view.findAll('tbody .setting-value').find(item => item.text() === label)!
  expect(cell.classes()).toContain('whitespace-normal')
  expect(cell.element.closest('.t-text-ellipsis')).toBeNull()
})

it.each([
  ['zh-CN',true], ['zh-CN',false], ['en-US',true], ['en-US',false],
] as const)('shows localized parameter choices and saves only the code (%s, platform=%s)', async (language, platform) => {
  localeState.code = language
  Object.assign(useSessionStore().current!, {tenantId:platform?'0':id,isSuperAdmin:platform,tenant:{id:platform?'0':id}})
  const optionLabels = { IMMEDIATE:t('parameters.immediate'), NEXT_LOGIN:t('parameters.nextLogin') }
  const row = { id, name:'Session policy', code:'auth.session_limit_apply', groupCode:'auth', valueType:'STRING',
    allowedValues:['NEXT_LOGIN','IMMEDIATE'], optionLabels, defaultValue:'NEXT_LOGIN', builtInValue:'IMMEDIATE',
    builtIn:true, isTenantOverridable:true, isSecret:false, version:8 }
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce(row).mockResolvedValueOnce({})
    .mockResolvedValueOnce(page({...row,defaultValue:'IMMEDIATE'}))
  const view = mount(SettingsPage, { global, props:{ resource:'parameters' } })
  await flushPromises()
  const table = view.get('tbody')
  expect(table.findAll('.boolean-tag.t-tag--primary.t-tag--light-outline:not(.t-size-s)').map(tag=>tag.text())).toEqual([t('common.yes'),t('common.yes')])
  expect(table.get('.boolean-tag.t-tag--default.t-tag--light-outline:not(.t-size-s)').text()).toBe(t('common.no'))
  expect(table.text()).toContain(optionLabels.NEXT_LOGIN)
  expect(table.text()).toContain(optionLabels.IMMEDIATE)
  expect(table.text()).not.toMatch(/NEXT_LOGIN|IMMEDIATE/)
  await button(view,'common.edit').trigger('click')
  await flushPromises()
  const select = view.findAllComponents(AdaptiveSelect).find(c => c.props('modelValue') === 'NEXT_LOGIN')!
  expect(select.get<HTMLInputElement>('input').element.value).toBe(optionLabels.NEXT_LOGIN)
  expect(selectOptions(select).map(o=>[o.value,o.label]))
    .toEqual(row.allowedValues.map(value => [value, optionLabels[value as keyof typeof optionLabels]]))
  select.vm.$emit('update:modelValue','IMMEDIATE')
  await flushPromises()
  expect(select.get<HTMLInputElement>('input').element.value).toBe(optionLabels.IMMEDIATE)
  expect(view.get('.form-grid').text()).not.toMatch(/NEXT_LOGIN|IMMEDIATE/)
  await view.get('.form-grid').trigger('submit')
  await flushPromises()
  const saved = api.mock.calls.find(([,options]) => options?.method === 'PUT')
  expect(saved?.[0]).toBe('/parameters/' + id)
  expect(saved?.[1]?.body).toMatchObject({defaultValue:'IMMEDIATE',version:8})
  expect(saved?.[1]?.body).not.toHaveProperty('optionLabels')
  expect(saved?.[1]?.body).not.toHaveProperty('allowedValues')
  view.unmount()
})
it('keeps labels scoped to each parameter and never substitutes codes or arbitrary defaults for missing labels', () => {
  const row = { allowedValues:['BOTH','UNKNOWN','EMPTY'], optionLabels:{ BOTH:'Two delivery channels', UNKNOWN:'UNKNOWN', EMPTY:' ' } }
  expect(parameterValueLabel(row,'BOTH')).toBe('Two delivery channels')
  expect(parameterValueLabel({...row,optionLabels:{BOTH:'Both sign-out methods'}},'BOTH')).toBe('Both sign-out methods')
  for (const value of ['UNKNOWN','EMPTY','OLD_VALUE',null]) expect(parameterValueLabel(row,value)).toBe('—')
  expect(initialForm('parameters',{...row,defaultValue:'OLD_VALUE'}).defaultValue).toBeUndefined()
  expect(parameterValueLabel({allowedValues:['101'],optionLabels:{101:'Group'}},'101')).toBe('Group')
  expect(parameterValueLabel({valueType:'BOOLEAN'},'False',{yes_no:[{value:'2',label:'No'}]})).toBe('No')
  expect(parameterValueLabel({valueType:'BOOLEAN'},'TRUE')).toBe(t('parameters.on'))
  expect(parameterValueLabel({valueType:'NUMBER'},0)).toBe('0')
  expect(parameterValueLabel({valueType:'STRING'},'BOTH')).toBe('BOTH')
})
it('loads raw parameter details for editing instead of persisting the translated name', async () => {
  const row = { id, name:'Translated', code:'site.name', valueType:'STRING', version:7 }
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce({ ...row, name:'Original' })
  const view = mount(SettingsPage, { global, props: { resource:'parameters' } })
  await flushPromises()
  await button(view,'common.edit').trigger('click')
  await flushPromises()
  expect(api.mock.calls[1][0]).toBe('/parameters/' + id)
  const input = view.findAll<HTMLInputElement>('.form-grid input').find(el => el.element.value === 'Original')!
  expect(input.element.value).toBe('Original')
  expect(api).toHaveBeenCalledTimes(2)
  view.unmount()
})
it('updates the live brand after editing site.title without overriding a tenant title', async () => {
  const session = useSessionStore()
  const row = { id, name:'Title', code:'site.title', groupCode:'site', valueType:'STRING',
    defaultValue:'Old', effectiveValue:'Old', builtIn:true, version:1 }
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce(row)
    .mockResolvedValueOnce({}).mockResolvedValueOnce({ ...session.current, siteTitle:'New portal' })
    .mockResolvedValueOnce(page(row))
  const view = mount(SettingsPage, { global, props: { resource:'parameters' } })
  await flushPromises()
  await button(view,'common.edit').trigger('click')
  await flushPromises()
  await view.findAll<HTMLInputElement>('.form-grid input').find(el => el.element.value === 'Old')!.setValue('New portal')
  await view.get('.form-grid').trigger('submit')
  await flushPromises()
  expect(session.brand.title).toBe('New portal')
  session.current = { ...session.current!, tenant: { ...session.tenant!, title:'Tenant' } }
  expect(session.brand.title).toBe('Tenant')
  view.unmount()
})
it('reloads the current watermark settings after a parameter update', async () => {
  const session = useSessionStore()
  const row = { id, name:'Opacity', code:'watermark.opacity', groupCode:'watermark', valueType:'NUMBER',
    defaultValue:'17', effectiveValue:'17', builtIn:true, isTenantOverridable:true, version:3 }
  const watermarkConfig = {enabled:true,opacity:23,gapX:120,gapY:150,fontSize:20}
  api.mockResolvedValueOnce(page(row)).mockResolvedValueOnce(row).mockResolvedValueOnce({})
    .mockResolvedValueOnce({...session.current,watermarkConfig}).mockResolvedValueOnce(page(row))
  const view = mount(SettingsPage, { global, props: { resource:'parameters' } })
  await flushPromises()
  await button(view,'common.edit').trigger('click')
  await flushPromises()
  await view.findAll<HTMLInputElement>('.form-grid input').find(el => el.element.value === '17')!.setValue('23')
  await view.get('.form-grid').trigger('submit')
  await flushPromises()
  expect(session.current?.watermarkConfig).toEqual(watermarkConfig)
  view.unmount()
})
it.each(['parameters'] as const)('refreshes effective values after saving %s', async resource => {
  const session = useSessionStore()
  const row = { id, name:'Size', code:'pagination.defaultSize', groupCode:'site', valueType:'NUMBER',
    defaultValue:'17', effectiveValue:'19', builtIn:true, isTenantOverridable:true, version:3 }
  api.mockResolvedValueOnce(page(row))
  api.mockResolvedValueOnce(row)
  api.mockResolvedValueOnce({}).mockResolvedValueOnce({ ...session.current, defaultPageSize:23, maxPageSize:47 })
    .mockResolvedValueOnce(page(row))
  const view = mount(SettingsPage, { global, props: { resource } })
  await flushPromises()
  await button(view,'common.edit').trigger('click')
  await flushPromises()
  const input = view.findAll<HTMLInputElement>('.form-grid input').find(el => el.element.value === '17')!
  await input.setValue('23')
  await view.get('.form-grid').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/' + resource + '/' + id, {
    method:'PUT', body:expect.objectContaining({version:3, defaultValue:'23'}),
  })
  expect(api.mock.calls.slice(-2).map(([url]) => url)).toEqual(['/auth/me','/' + resource])
  expect(session.current?.defaultPageSize).toBe(23)
  view.unmount()
})
it('tests storage connectivity and disables deletion of default configs', async () => {
  api.mockResolvedValueOnce(page({ id, provider:'LOCAL', isDefault:true })).mockResolvedValueOnce({ provider:'LOCAL', reachable:true, detail:'Writable' })
  const view = mount(SettingsPage, { global, props: { resource:'storage-configs' } })
  await flushPromises()
  expect(button(view,'common.delete').attributes('disabled')).toBeDefined()
  await button(view,'storage.test').trigger('click')
  await flushPromises()
  expect(view.text()).toContain('Writable')
  expect(api).toHaveBeenCalledTimes(2)
  view.unmount()
})
it('uploads multipart without exposing an internal business ID and downloads the original binary', async () => {
  const blob = new Blob(['sample'])
  api.mockResolvedValueOnce(page()).mockResolvedValueOnce({users:[], orgs:[]}).mockResolvedValueOnce({maxFileBytes:60}).mockResolvedValueOnce({}).mockResolvedValueOnce(page({ id, originalName:'sample.txt', sizeBytes:6 })).mockResolvedValueOnce(blob)
  const view = mount(SettingsPage, { global, props: { resource:'files' } })
  await flushPromises()
  await button(view,'files.add').trigger('click')
  await flushPromises()
  const confirm = () => view.get('button[type="submit"][form]')
  expect(confirm().attributes('disabled')).toBeDefined()
  await view.get('.form-grid').trigger('submit')
  expect(api.mock.calls.some(([,options]) => options?.body instanceof FormData)).toBe(false)
  const file = await choose(view,'sample.txt')
  expect(confirm().attributes('disabled')).toBeUndefined()
  expect(view.find('input[aria-label="Business ID"]').exists()).toBe(false)
  await view.get('.form-grid').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/files/transfer-options')
  const data = api.mock.calls.find(([, options]) => options?.body instanceof FormData)![1]!.body as FormData
  expect(data.get('file')).toBe(file)
  expect(data.has('bizId')).toBe(false)
  await button(view,'common.download').trigger('click')
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[0]).toBe('/files/'+id+'/download')
  expect(saveBlob).toHaveBeenCalledWith(blob,'sample.txt')
  view.unmount()
})
it.each(['users','orgs'] as const)('previews %s CSV, requires skip consent, consumes the token once and delivers credentials', async kind => {
  api.mockResolvedValueOnce({maxRows:125,maxUploadBytes:15000,deliveryMode:'MANUAL'}).mockResolvedValueOnce({ kind, importToken:'batch', summary:{ total:2,createCount:1,errorCount:1,updateCount:0,unchangedCount:0 },
    rows:[{ rowNo:2, valid:false, action:'ERROR', reason:'Invalid line', data:{ code:'X' } }] })
    .mockResolvedValueOnce({ createdCount:1,updatedCount:0,skippedCount:1,failedRows:[],initialPasswords:kind === 'users' ? [{ account:'demo', initialPassword:'example-once' }] : [] })
  const view = mount(ImportCsvDialog, { global, props: { kind } })
  await choose(view, 'items.csv')
  expect(button(view,'imports.preview').attributes('disabled')).toBeDefined()
  await view.get('label.t-radio:has(input[value="UPSERT"])').trigger('click')
  await button(view,'imports.preview').trigger('click')
  await flushPromises()
  expect(api.mock.calls[0][0]).toBe('/org-imports/limits')
  expect(view.text()).toContain('125')
  expect(api.mock.calls[1][1]!.body.get('mode')).toBe('UPSERT')
  expect(api.mock.calls[1][1]!.body.get('kind')).toBe(kind)
  expect(view.text()).toContain('Invalid line')
  expect(view.getComponent(ListPagination).props()).toMatchObject({ total: 1, page: 1, size: 20 })
  expect(button(view,'imports.commit').attributes('disabled')).toBeDefined()
  await view.findAll('input[type=checkbox]').at(-1)!.setValue(true)
  expect(view.text()).toContain('Invalid line')
  expect(button(view, 'imports.commit').attributes('disabled')).toBeUndefined()
  expect(api).toHaveBeenCalledTimes(2)
  await button(view,'imports.commit').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/org-imports/commit', { method:'POST', body:{ mode:'UPSERT', importToken:'batch', skipErrors:true } })
  expect(view.emitted('saved')).toHaveLength(1)
  expect(view.text().includes('example-once')).toBe(kind === 'users')
  expect(view.findComponent(ListPagination).exists()).toBe(false)
  expect(view.text()).not.toContain(t('imports.commit'))
  expect(api).toHaveBeenCalledTimes(3)
  view.unmount()
})

it('sends create-only in the upload and uses the same token for the error receipt after commit',async ()=>{
  const file = new Blob(['receipt'])
  const bad = {rowNo:2,reason:'Duplicate',valid:false,data:{account:'taken'}}
  api.mockResolvedValueOnce({maxRows:9,maxUploadBytes:50,deliveryMode:'EMAIL'})
    .mockResolvedValueOnce({kind:'users',importToken:'checked',summary:{total:2,errorCount:1},rows:[bad]})
    .mockResolvedValueOnce({failedRows:[bad],deliveryMode:'EMAIL',deliveryFailures:['rejected'],initialPasswords:[]})
    .mockResolvedValueOnce(file)
  const view=mount(ImportCsvDialog,{global,props:{kind:'users'}})
  await choose(view,'items.xlsx')
  await view.get('label.t-radio:has(input[value="CREATE_ONLY"])').trigger('click')
  await button(view,'imports.preview').trigger('click')
  await flushPromises()
  expect(api.mock.calls[1][1]!.body.get('mode')).toBe('CREATE_ONLY')
  await view.findAll('input[type=checkbox]').at(-1)!.setValue(true)
  await button(view,'imports.commit').trigger('click')
  await flushPromises()
  expect(view.text()).toContain('rejected')
  expect(view.getComponent(ListPagination).props()).toMatchObject({ total: 1, page: 1, size: 20 })
  await chooseFormat(view,t('sheets.excel'))
  expect(api).toHaveBeenCalledWith('/org-imports/errors',{method:'POST',query:{format:'xlsx'},body:{importToken:'checked'},blob:true})
  expect(api.mock.calls.filter(([path])=>path.endsWith('/commit'))).toHaveLength(1)
  view.unmount()
})

it('validates server-provided ranges, enums, reminder days and extension lists on both parameter forms', () => {
  for (const resource of ['parameters'] as const) {
    const field = (row:Row) => formFields(resource,{},row).find(f => f.key === (resource === 'parameters' ? 'defaultValue':'value'))!
    const limits = field({code:'notice.home_count',valueType:'NUMBER',minValue:0,maxValue:5})
    expect(limits.help).toContain(t('settings.parameterRange',{min:0,max:5}))
    expect(limits.help).not.toMatch(/file|bytes|文件|字节|[{}]/i)
    for (const v of ['0','5']) expect(limits.validate!(v)).toBe('')
    for (const v of ['-1','5.1','1e0','6']) expect(limits.validate!(v)).toBeTruthy()
    const toggle = field({valueType:'STRING',allowedValues:['0','1']})
    expect(toggle.options?.map(o=>o.value)).toEqual(['0','1'])
    expect(toggle.validate!('0')).toBe('')
    expect(toggle.validate!('false')).toBeTruthy()
    expect(field({code:'file.allowed_extensions'}).validate!('.txt, pdf')).toBe('')
    expect(field({code:'file.blocked_extensions'}).validate!('pdf,*')).toBeTruthy()
    expect(field({code:'tenant.expiry_reminder_days'}).validate!('0,2')).toBeTruthy()
  }
  expect(reminderDays('2, 30，2, 36500')).toEqual([36500,30,2])
  for (const value of ['','1.5','30,','0','36501']) expect(reminderDays(value)).toEqual([])
})
it('distinguishes private parameters from company overrides and reloads inherited values after reset',async()=>{
  const store = useSessionStore()
  store.current = {...store.current!,tenantId:'20',isSuperAdmin:false,tenant:{...store.tenant!,id:'20'}}
  const inherited = {id,tenantId:'0',code:'site.custom',name:'Global',source:'SYSTEM',isTenantOverridable:true,builtIn:true}
  const local = {...inherited,id:'99',code:'site.local',tenantId:'20',name:'Private',builtIn:false,source:'TENANT'}
  const override = {...inherited,source:'TENANT',isOverridden:true,canReset:true}
  vi.spyOn(dialogs,'confirmAction').mockResolvedValue(undefined)
  api.mockResolvedValueOnce(page(override,local)).mockResolvedValueOnce(inherited).mockResolvedValueOnce(page(inherited,local))
  const view = mount(SettingsPage,{global,props:{resource:'parameters'}})
  await flushPromises()
  const rows = () => view.findAll('tbody tr')
  const reset = (index:number) => rows()[index].findAll('button').find(el => actionName(el) === t('workspace.reset'))!
  expect(rows()[1].text()).toContain(t('settings.private'))
  expect(reset(1).attributes('disabled')).toBeDefined()
  await reset(0).trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/parameters/' + id + '/reset',{method:'POST'})
  expect(reset(0).attributes('disabled')).toBeDefined()
  expect(rows()[0].text()).toContain(t('wave.sourceSYSTEM'))
  view.unmount()
})
it('keeps built-in parameter metadata without a restore action',async()=>{
  api.mockResolvedValueOnce(page({id,code:'item',builtIn:true,source:'SYSTEM',version:5,name:'Number',builtInValue:'9',defaultValue:'7'}))
  const view=mount(SettingsPage,{global,props:{resource:'parameters'}})
  await flushPromises()
  expect(tableColumn(view, 'groupCode').title).toBe(t('menus.group'))
  for (const key of ['name','code']) {
    const col = tableColumn(view, key)
    expect(Number(col.width)).toBe(key === 'code' ? 256 : 224)
    expect(col.minWidth).toBe(col.width)
    expect(Number(col.minWidth)).toBeGreaterThanOrEqual(220)
    expect(col.ellipsis).toBe(false)
  }
  for (const key of ['defaultValue','builtInValue']) {
    const col = tableColumn(view, key)
    expect(Number(col.minWidth)).toBeGreaterThanOrEqual(128)
    expect(Number(col.minWidth)).toBeLessThan(200)
    expect(col.ellipsis).toBe(key === 'builtInValue')
  }
  expect(view.text()).toContain(t('wave.sourceSYSTEM'))
  expect(view.findAll('button').map(actionName)).not.toContain(t('common.restore'))
  view.unmount()
})
it('locks explicit reminder plans and saves an ordinary plan as one normalized request',async()=>{
  const view = mount(SettingsOptions,{global,props:{enterprise:true,editable:true}})
  api.mockResolvedValueOnce({days:[3],channel:'EMAIL',explicitPlan:true})
  await button(view,'wave.reminders').trigger('click')
  await flushPromises()
  expect(view.text()).toContain(t('wave.explicit'))
  expect(view.text()).not.toContain(t('common.save'))
  await button(view,'common.close').trigger('click')
  await flushPromises()
  api.mockResolvedValueOnce({days:[3],channel:'BOTH',explicitPlan:false}).mockResolvedValueOnce({})
  await button(view,'wave.reminders').trigger('click')
  await flushPromises()
  await view.get('input').setValue('7,30,7')
  await button(view,'common.save').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/expiry-reminders',{method:'PUT',body:{days:[30,7],channel:'BOTH'}})
  view.unmount()
})
it('edits only changed interface keys and publishes the saved draft version',async()=>{
  const confirm = vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  const bundle = { version:3, publishedVersion:2, texts:{'common.save':'Original'} }
  api.mockResolvedValueOnce(bundle).mockResolvedValueOnce({...bundle,version:2}).mockResolvedValueOnce({...bundle,version:4,texts:{'common.save':'Save it'}})
    .mockResolvedValueOnce({...bundle,version:4,texts:{'common.save':'Save it'}})
    .mockResolvedValueOnce({...bundle,version:5,publishedVersion:3})
  const view = mount(BundleEditor,{global,props:{code:'en-US'}})
  await flushPromises()
  await view.get('[data-key="common.save"] .term-actions button').trigger('click')
  await view.get('textarea').setValue('Save it')
  await button(view,'form.confirm').trigger('click')
  await flushPromises()
  expect(api.mock.calls[2]).toEqual(['/languages/en-US/draft',{method:'PUT',body:{version:3,texts:{'common.save':'Save it'}}}])
  await view.get('button.publish').trigger('click')
  await flushPromises()
  expect(api.mock.calls[4]).toEqual(['/languages/en-US/publish',{method:'POST',body:{version:4}}])
  confirm.mockRestore()
  view.unmount()
})
it('loads an available personal preference and the published bundle without asking for management permission',async()=>{
  api.mockResolvedValueOnce([{code:'ar',name:'Arabic',direction:'RTL',publishedVersion:3},...original])
    .mockResolvedValueOnce({code:'ar'}).mockResolvedValueOnce({code:'ar',texts:{'common.save':'حفظ'}})
  await loadLanguages(undefined,id,true)
  expect(document.documentElement.dir).toBe('rtl')
  expect(t('common.save')).toBe('حفظ')
  expect(api.mock.calls.map(([url])=>url)).toEqual(['/languages/active','/account/language','/languages/ar/bundle'])
  expect(api.mock.calls[0][1]?.query.tenantId).toBe(id)
  api.mockResolvedValueOnce([original[0]])
  await loadLanguages(undefined,'other',false)
  expect(localeState.code).toBe(original[0].code)
  expect(localeState.texts).toEqual({})
})
it.each([
  ['dict-types','SysDictType','name','TENANT'],
  ...['TENANT','SYSTEM',''].map(scope => ['dict-items','SysDictData','label',scope]),
])('saves tenant %s translations through /content-translations for %s.%s (%s)', async(resource,entityName,fieldName,ownerScope)=>{
  const session = useSessionStore()
  session.current = {...session.current!,tenantId:id,isSuperAdmin:false,tenant:{...session.tenant!,id},permissions:['dict.manage','languages.manage']}
  api.mockResolvedValueOnce([{langCode:'zh-CN',content:'Previous'}]).mockResolvedValueOnce([])
  const editor = useContentTranslations(resource)
  const row = {id,tenantId:id,ownerScope,[fieldName]:'Source'}
  editor.reset(row)
  await editor.load()
  expect(editor.values['zh-CN']).toBe('Previous')
  editor.values['zh-CN']=''
  await editor.persist(async()=>row)
  expect(api.mock.calls[0]).toEqual(['/content-translations',{query:{entityName,fieldName,entityId:id}}])
  expect(api.mock.calls[1]).toEqual(['/content-translations',{method:'PUT',body:{entityName,fieldName,entityId:id,translations:[{langCode:'zh-CN',content:''}]}}])
  expect(api).toHaveBeenCalledTimes(2)
  expect(editor.dirty).toBe(false)
})

it('allows clearing the enterprise language set without changing the current workspace language', async()=>{
  const view = mount(SettingsOptions,{global,props:{enterprise:true,editable:true}})
  api.mockResolvedValueOnce({codes:['en-US']}).mockResolvedValueOnce({codes:[]}).mockResolvedValueOnce([original[0]])
  await button(view,'wave.tenantLanguages').trigger('click')
  await flushPromises()
  view.getComponent(AdaptiveSelect).vm.$emit('update:modelValue',[])
  await button(view,'common.save').trigger('click')
  await flushPromises()
  expect(api.mock.calls[1]).toEqual(['/languages/tenant',{method:'PUT',body:{codes:[]}}])
  expect(activeLanguages.value.map(item=>item.code)).toEqual(['zh-CN'])
  expect(localeState.code).toBe('en-US')
  view.unmount()
})
it('discards an older tenant bundle arriving after a new tenant is selected',async()=>{
  let finish!:(value:unknown)=>void
  api.mockResolvedValueOnce([{...original[0],publishedVersion:1}])
    .mockImplementationOnce(()=>new Promise(resolve=>{finish=resolve}))
    .mockResolvedValueOnce([{...original[1],publishedVersion:2}])
    .mockResolvedValueOnce({code:'en-US',texts:{'common.save':'Second'}})
  const first = loadLanguages(undefined,'100')
  await flushPromises()
  await loadLanguages(undefined,'200')
  finish({code:'zh-CN',texts:{'common.save':'First'}})
  await first
  expect(t('common.save')).toBe('Second')
  expect(localeState.code).toBe('en-US')
})

it('only submits the writable parts of tenant notice defaults',async()=>{
  const policy = {publishMode:'APPROVAL',contentFormat:'HTML',receiptMode:'AUTO'}
  api.mockResolvedValueOnce({...policy,attachmentSource:'DIRECT'}).mockResolvedValueOnce(policy)
  const view = mount(SettingsOptions,{global,props:{enterprise:true,editable:true}})
  await button(view,'wave.draftPolicy').trigger('click')
  await flushPromises()
  expect(view.text()).toContain(t('wave.draftPolicyHint'))
  await button(view,'common.save').trigger('click')
  await flushPromises()
  expect(api.mock.calls).toEqual([['/notices/draft-defaults'],['/notices/draft-defaults',{method:'PUT',body:policy}]])
  expect(view.emitted('saved')).toHaveLength(1)
  view.unmount()
})
it('honors tenant byte limits and blocked extensions before multipart upload and reports transport progress',async()=>{
  const limits = {maxFileBytes:3,allowedExtensions:['txt','jpg'],blockedExtensions:['JPG']}
  expect(validateUpload(new File(['abcd'],'a.txt'),limits)).toBe(t('files.tooLarge'))
  expect(validateUpload(new File(['ab'],'a.jpg'),limits)).toBe(t('wave.extension'))
  expect(validateUpload(new File(['ab'],'a.pdf'),limits)).toBe(t('wave.extension'))
  const policy = useUploadPolicy()
  api.mockResolvedValueOnce(limits).mockImplementationOnce(async(_,options)=>{
    options?.onUploadProgress(3,10)
    expect(policy.progress.value).toBe(30)
    return {id}
  })
  await policy.load()
  await expect(policy.upload(new File(['ab'],'a.jpg'),{})).rejects.toThrow(t('wave.extension'))
  expect(api).toHaveBeenCalledTimes(1)
  await expect(policy.upload(new File(['abc'],'a.TxT'),{})).resolves.toEqual({id})
  expect(policy.progress.value).toBeUndefined()
})
const fileRow = {id,originalName:'one.txt',sizeBytes:9,ownerUserId:'15',orgId:'3',version:12,tags:['old'],visibility:'PRIVATE'}
it.each([true, false])('waits for the complete file editor before opening the panel (transfer %s)', async transfer => {
  let release!: () => void
  const loading = new Promise<void>(resolve => { release = resolve })
  api.mockImplementation(async url => {
    if (url === '/files/transfer-options') {
      await loading
      return { users: [], orgs: [] }
    }
    if (!transfer) await loading
    return fileRow
  })
  const view = mount(FileDetails, { props: { id, transfer }, global: { stubs: { teleport: true } } })
  try {
    await flushPromises()
    expect(view.find('.page-dialog').exists()).toBe(false)
    release()
    await flushPromises()
    expect(view.findAll('.page-dialog')).toHaveLength(1)
    expect(view.get('.details').text()).toContain(fileRow.originalName)
    if (transfer) expect(view.findAllComponents(AdaptiveSelect)).toHaveLength(2)
    else expect(view.find('textarea').exists()).toBe(true)
  } finally { release(); view.unmount() }
})
it('can reload file metadata from a failed first read without showing a blank editor', async () => {
  api.mockRejectedValueOnce(new Error('File unavailable')).mockResolvedValueOnce(fileRow)
  const view = mount(FileDetails, { props: { id, transfer: false }, global: { stubs: { teleport: true } } })
  await flushPromises()
  expect(view.get('.t-alert').text()).toContain('File unavailable')
  await button(view, 'common.refresh').trigger('click')
  await flushPromises()
  expect(view.find('.t-alert').exists()).toBe(false)
  expect(view.get('.details').text()).toContain(fileRow.originalName)
})
it('updates metadata with the read version, keeping ownership outside the edit request',async()=>{
  api.mockResolvedValueOnce(fileRow).mockResolvedValueOnce({})
  const view = mount(FileDetails,{global,props:{id,transfer:false}})
  await flushPromises()
  await view.get('textarea').setValue(' Update ')
  view.findAllComponents(AdaptiveSelect)[0].vm.$emit('update:modelValue',['one','two','one'])
  await button(view,'common.save').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/files/'+id,{method:'PUT',body:{version:12,description:'Update',tags:['one','two'],visibility:'PRIVATE'}})
  expect(view.emitted('changed')).toHaveLength(1)
  view.unmount()
})
it.each([true,false])('requires named transfer options before submitting, available = %s',async available=>{
  useSessionStore().current!.directPermissions=['file.transfer']
  api.mockResolvedValueOnce(fileRow)
  if (available) api.mockResolvedValueOnce({users:[{id:'11',name:'User'}],orgs:[{id:'21',name:'Sales'}]})
  else api.mockRejectedValueOnce(new ApiError(403,{}))
  api.mockResolvedValueOnce({})
  const view = mount(FileDetails,{global,props:{id,transfer:true}})
  await flushPromises()
  expect(api.mock.calls[1][0]).toBe('/files/transfer-options')
  if (available) {
    const selects = view.findAllComponents(AdaptiveSelect)
    selects[0].vm.$emit('update:modelValue','11')
    selects[1].vm.$emit('update:modelValue','21')
    await flushPromises()
  } else {
    expect(view.text()).toContain(t('wave.transferId'))
    expect(view.findAll('input')).toHaveLength(0)
    expect((await button(view,'files.transfer')).attributes('disabled')).toBeDefined()
    view.unmount()
    return
  }
  await button(view,'files.transfer').trigger('click')
  await flushPromises()
  expect(api.mock.calls[2]).toEqual(['/files/'+id+'/transfer',{method:'PUT',body:{version:12,ownerUserId:'11',orgId:'21'}}])
  view.unmount()
})
it.each(['restore','purge'])('confirms single and selected recycle bin actions for %s only',async action=>{
  useSessionStore().current!.directPermissions=['file.'+action]
  const confirm = vi.mocked(dialogs.confirmAction)
  api.mockImplementation(async path=>path==='/files/trash'?page(fileRow,{...fileRow,id:'12',originalName:'two.txt'}):1)
  const view = mount(FileTrash,{global,props:{days:12}})
  await flushPromises()
  const purge = action==='purge'
  const method = purge?'DELETE':'POST'
  expect(view.text()).toContain(t('wave.trashDays',{days:12}))
  expect(view.findAll('button').some(b => b.attributes('aria-label') === t(purge?'files.restoreFile':'files.erase'))).toBe(false)
  await button(view,purge?'files.erase':'files.restoreFile').trigger('click')
  await flushPromises()
  expect(api.mock.calls[1]).toEqual(['/files/'+id+'/'+action,{method}])
  for (const cb of view.findAll('input[type=checkbox]')) await cb.setValue(true)
  await view.get('form button:last-child').trigger('click')
  await flushPromises()
  expect(api.mock.calls[3]).toEqual(['/files/trash/'+action,{method,body:{ids:[id,'12']}}])
  expect(confirm).toHaveBeenCalledTimes(purge ? 4 : 2)
  expect(confirm.mock.calls.filter(([body])=>body === t('wave.irreversible'))).toHaveLength(purge ? 2 : 0)
  expect(view.emitted('changed')).toHaveLength(2)
  view.unmount()
})

it.each(['file.transfer','file.upload','file.download','file.view','file.manage'])('checks direct download rights for %s despite implied list access',async permission=>{
  useSessionStore().current!.permissions=['file.view',permission]
  useSessionStore().current!.directPermissions=[permission]
  const row = {...fileRow,canPreview:true,ownerUserId:'9100000000000123456',orgId:'9100000000000123457',bizId:'9100000000000123458'}
  api.mockImplementation(async url => url === '/files' ? page(row) : url === '/files/transfer-options' ? {
    users:[{id:row.ownerUserId,name:'Hua'}], orgs:[{id:row.orgId,name:'Support'}],
  } : row)
  const view = mount(SettingsPage,{global,props:{resource:'files'}})
  await flushPromises()
  const canDownload=['file.download','file.manage','file.view'].includes(permission)
  const canTransfer = ['file.transfer','file.manage'].includes(permission)
  expect(api.mock.calls.some(([url]) => url === '/files/transfer-options')).toBe(canTransfer)
  expect(view.get('tbody').text()).not.toMatch(/\d{15,}/)
  expect(view.get('tbody').text().includes('Hua')).toBe(canTransfer)
  expect(view.get('tbody').text().includes('Support')).toBe(canTransfer)
  const visible=(key:string)=>view.findAll('button').some(b=>actionName(b)===t(key))
  expect(visible('common.download')).toBe(canDownload)
  expect(visible('common.preview')).toBe(canDownload)
  await clickAction(view,t('common.detail'))
  await flushPromises()
  expect(view.findAll('button').filter(b=>actionName(b)===t('common.download'))).toHaveLength(canDownload?2:0)
  view.unmount()
})


const groupId = '9100000000000000123'
const targetId = '9100000000000000124'
const item = { id:targetId, dictTypeId:groupId, label:'Open', value:'0', ownerScope:'SYSTEM' }
async function translations(row?: Row, readTargets = true, isEnum = false) {
  if (readTargets) useSessionStore().current!.permissions.push('dict.manage')
  api.mockImplementation(async (path, options) => {
    if (options?.method) return {}
    if (path === '/languages') return page(...original)
    if (path === '/lang-texts') return row ? page(row) : page()
    if (row && path === '/lang-texts/' + row.id) return row
    if (path === '/lang-texts/error-options') return Object.keys(translatableErrors).map(key=>({ value:key.slice('error.'.length), label:t(key) }))
    if (path === '/lang-texts/menu-options') return [
      { id:targetId, parentId:groupId, title:'Orders', sortNo:2 },
      { id:groupId, parentId:'0', title:'Tools', sortNo:1 },
    ]
    if (path === '/dict-types') return page({ id:groupId,name:'Order status',code:'status',isEnum })
    if (path === '/dict-items/' + targetId) return item
    if (path === '/dict-items') return page({...item,isEnum,source:isEnum?'ENUM':'SYSTEM'},{...item,id,ownerScope:'TENANT'})
    if (path === '/menus/my') return []
    return {}
  })
  const view = mount(SettingsPage,{global,props:{ resource:'lang-texts' }})
  await flushPromises()
  await button(view,'bundle.business').trigger('click')
  await flushPromises()
  await button(view,row ? 'common.edit' : 'common.add').trigger('click')
  await flushPromises()
  const select = (key:string) => view.findAllComponents(AdaptiveSelect).find(s=>s.element.closest('.form-grid') && s.props('ariaLabel')===t(key))!
  async function chooseField(key:string, value:string) {
    const input = select(key)
    expect(input.props('filterable')).toBe(true)
    expect(selectOptions(input).map(o => o.value)).toContain(value)
    input.vm.$emit('update:modelValue',value)
    await flushPromises()
  }
  async function submit() {
    await view.get('textarea').setValue('Updated')
    await view.get('.form-grid').trigger('submit')
    await flushPromises()
  }
  return {view, select, chooseField, submit}
}

it.each([
  ['SysMenu','title',targetId,'translation.menuTarget',''],
  ['SysDictType','name',groupId,'facet.types',''],
  ['SysDictData','label',targetId,'translation.item','SYSTEM'],
  ['SysDictData','label',id,'translation.item','TENANT'],
  ['SysErrorCode','DUPLICATE','0','translation.errorCode',''],
])('selects and submits the exact %s target and no picker metadata',async (type,fieldName,entityId,key,ownerScope)=>{
  const {view,select,chooseField,submit}=await translations()
  await chooseField('translation.type',type)
  if (ownerScope) {
    expect(select(key).props('disabled')).toBe(true)
    await chooseField('facet.types',groupId)
    expect(api).toHaveBeenCalledWith('/dict-items',expect.objectContaining({query:expect.objectContaining({dictTypeId:groupId})}))
    expect(selectOptions(select(key)).map(option => option.value)).toEqual([targetId,id])
  }
  const labels=selectOptions(select(key)).map(o => o.label)
  if (type==='SysMenu') expect(labels).toEqual(['Tools','　Orders'])
  if (type==='SysErrorCode') {
    expect(labels).toHaveLength(242)
    expect(Object.keys(translatableErrors)).toHaveLength(242)
    expect(labels).toContain(t('error.OA_SIGNATURE_REQUIRED'))
    expect(labels).toContain(t('error.OA_FLOW_INVALID'))
    expect(labels).toContain(t('error.DUPLICATE'))
    expect(labels).toContain(t('error.MENU_EXTERNAL_URL_INVALID'))
    expect(select('settings.entityId')).toBeUndefined()
  }
  await chooseField(key,type==='SysErrorCode' ? fieldName : entityId)
  await chooseField('translation.language','en-US')
  await submit()
  expect(api).toHaveBeenCalledWith('/lang-texts',{method:'POST',body:{
    entityName:type, entityId, fieldName, langCode:'en-US',content:'Updated',
  }})
  view.unmount()
})

it('loads error options only on demand and refreshes their labels without exposing codes or unavailable choices', async () => {
  const {view, select, chooseField} = await translations()
  expect(api.mock.calls.some(([path]) => path === '/lang-texts/error-options')).toBe(false)
  api.mockResolvedValueOnce([{ value:'NEW_SERVER_CODE',label:'Updated by server' },{value:'UNNAMED',label:'  '}])
  await chooseField('translation.type','SysErrorCode')
  expect(api).toHaveBeenCalledWith('/lang-texts/error-options', expect.objectContaining({signal:expect.any(AbortSignal)}))
  expect(selectOptions(select('translation.errorCode')).map(({value,label}) => ({value,label})))
    .toEqual([{value:'NEW_SERVER_CODE',label:'Updated by server'}])
  api.mockResolvedValueOnce([])
  localeState.code = 'zh-CN'
  await flushPromises()
  expect(selectOptions(select('translation.errorCode'))).toEqual([])
  expect(view.text()).toContain(t('translation.empty'))
})

it('does not replace the current dictionary options when a previous error catalog request resolves late', async () => {
  const {select, chooseField} = await translations()
  let finish!: (data: unknown) => void
  api.mockReturnValueOnce(new Promise(resolve => { finish = resolve }))
  await chooseField('translation.type','SysErrorCode')
  const signal = api.mock.calls.find(([url]) => url === '/lang-texts/error-options')![1]!.signal
  await chooseField('translation.type','SysDictType')
  expect(signal.aborted).toBe(true)
  finish([{value:'DUPLICATE',label:'Already assigned'}])
  await flushPromises()
  expect(selectOptions(select('facet.types')).map(item => item.label)).toEqual(['Order status'])
})

it('retains a saved custom association without echoing its numeric identifier in an editable field', async () => {
  const row={id,version:3,entityName:'OrderItem',entityId:targetId,fieldName:'name',langCode:'en-US',content:'Example'}
  const {view,submit}=await translations(row)
  expect(view.findAll('input').some(input => input.element.value === targetId)).toBe(false)
  expect(view.text()).not.toContain(targetId)
  await submit()
  expect(api).toHaveBeenCalledWith('/lang-texts/'+id,expect.objectContaining({body:expect.objectContaining({entityId:targetId,version:3,content:'Updated'})}))
})

it('recovers the dictionary parent and label without dirtying the saved target and filters by type',async()=>{
  const row={id,version:9,entityName:'SysDictData',entityId:targetId,fieldName:'label',langCode:'en-US',content:'Open'}
  const {view,select,submit}=await translations(row)
  expect(view.get('.t-tag.t-tag--success.t-tag--light-outline').text()).toBe(t('translation.itemLabel'))
  expect(select('facet.types').props('modelValue')).toBe(groupId)
  expect(selectOptions(select('translation.item'))[0]).toMatchObject({ label:'Open', value:targetId })
  await submit()
  const {id:recordId,...data}=row
  expect(api).toHaveBeenCalledWith('/lang-texts/'+recordId,{method:'PUT',body:{...data,content:'Updated'}})
  view.get('.toolbar').findAllComponents(AdaptiveSelect)[0].vm.$emit('update:modelValue','SysDictType')
  await view.get('form.toolbar').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/lang-texts',expect.objectContaining({query:expect.objectContaining({entityName:'SysDictType'})}))
  view.unmount()
})

it('uses language-managed menu options and targetLabel for company translations without menu administration',async()=>{
  const session=useSessionStore()
  session.current={...session.current!,tenantId:'9',tenant:{...session.tenant!,id:'9'},isSuperAdmin:false,permissions:['languages.manage']}
  const row={id,version:6,entityName:'SysMenu',entityId:targetId,fieldName:'title',langCode:'en-US',content:'Order',targetLabel:'Orders'}
  const {view,select,submit}=await translations(row,false)
  expect(selectOptions(select('translation.menuTarget')).map(o=>o.label)).toEqual(['Tools','　Orders'])
  expect(api).toHaveBeenCalledWith('/lang-texts/menu-options',{signal:expect.any(AbortSignal)})
  expect(api).toHaveBeenCalledWith('/lang-texts/'+id)
  expect(api.mock.calls.some(([path])=>path==='/menus')).toBe(false)
  expect(view.get('tbody').text()).toContain('Orders')
  expect(view.text()).not.toContain(targetId)
  expect(view.text()).not.toContain(t('translation.permission'))
  await submit()
  expect(api).toHaveBeenCalledWith('/lang-texts/'+id,expect.objectContaining({body:expect.objectContaining({entityId:targetId,version:6})}))
  view.unmount()
})

it('keeps an existing custom target and clears preset state when switching away', async()=>{
  const row={id,version:2,entityName:'OrderItem',entityId:targetId,fieldName:'displayName',langCode:'en-US',content:'Name'}
  const {view,select,chooseField,submit}=await translations(row)
  expect(select('translation.type').props('modelValue')).toBe('custom')
  const field=(key:string)=>view.get<HTMLInputElement>('.form-grid input[aria-label="'+t(key)+'"]')
  expect(field('settings.entityName').element.value).toBe('OrderItem')
  expect(view.findAll('input').some(input => input.element.value === targetId)).toBe(false)
  expect(view.text()).not.toContain(targetId)
  await chooseField('translation.type','SysDictData')
  await chooseField('facet.types',groupId)
  await chooseField('translation.item',targetId)
  await chooseField('translation.type','SysErrorCode')
  await chooseField('translation.errorCode','DUPLICATE')
  await chooseField('translation.type','custom')
  expect(field('settings.entityId').element.value).toBe('')
  await field('settings.entityName').setValue('OrderItem')
  await field('settings.entityId').setValue(targetId)
  await field('settings.fieldName').setValue('displayName')
  await submit()
  const {id:recordId,...data}=row
  expect(api).toHaveBeenCalledWith('/lang-texts/'+recordId,{method:'PUT',body:{...data,content:'Updated'}})
  view.unmount()
})

it('ignores late menu options after switching to a dictionary and keeps translation text',async()=>{
  const {view, select,chooseField}=await translations()
  let resolveMenus!: (data:unknown)=>void
  api.mockReturnValueOnce(new Promise(resolve=>{resolveMenus=resolve}))
  await view.get('textarea').setValue('Keep this draft')
  await chooseField('translation.type','SysMenu')
  await chooseField('translation.type','SysDictType')
  resolveMenus(page({id:'3',code:'wrong',title:'Wrong'}))
  await flushPromises()
  expect(selectOptions(select('facet.types'))[0].label).toBe('Order status')
  expect(view.get('textarea').element.value).toBe('Keep this draft')
  view.unmount()
})

it('keeps the ID when an old dictionary item no longer resolves',async()=>{
  const row={id,version:6,entityName:'SysDictData',entityId:'991',fieldName:'label',langCode:'en-US',content:'Old'}
  const {view,select,submit}=await translations(row)
  expect(view.text()).toContain(t('translation.unavailable'))
  expect(select('translation.item').props('modelValue')).toBe('991')
  await submit()
  expect(api).toHaveBeenCalledWith('/lang-texts/'+id,expect.objectContaining({body:expect.objectContaining({entityId:'991',version:6})}))
  view.unmount()
})

it('recognizes both seeded audit ID formats as built-in translations', () => {
  const key = 'audit.changeId'
  const languages = [{code:'zh-CN', name:'中文'}, {code:'en-US', name:'English'}]
  for (const english of [' (ID: {id})','(ID: {id})']) {
    const { terms, counts } = bundleTerms(languages, new Map([
      ['zh-CN', {overriddenKeys:[],texts:{[key]:'（ID：{id}）'}}], ['en-US', {overriddenKeys:[],texts:{[key]:english}}],
    ]))
    const term = terms.find(row => row.key === key)!
    expect(term.statuses).toEqual(['builtin'])
    expect(term.cells.map(cell => cell.value)).toEqual(['（ID：{id}）','(ID: {id})'])
    expect(counts.custom).toBe(0)
  }
})

it('counts built-ins, overrides and missing terms independently of the operator locale', () => {
  const total = Object.keys(defaultTexts).length
  for (const [code,baseline] of [['zh-CN','保存'],['en-US','Save'],['en-GB','Save'],['ja-JP','']]) {
    const catalog = bundleTerms([{code,name:code}],new Map([[code,{overriddenKeys:[],texts:{'common.save':baseline,'common.edit':'Override'}}]]))
    expect(catalog.counts).toEqual({builtin:baseline ? total-1 : 0, custom:1, missing:baseline ? 0 : total-1})
    const save = catalog.terms.find(row => row.key === 'common.save')!
    expect(save.cells[0].value).toBe(baseline)
    expect(matchesTerm(save,baseline ? 'builtin':'missing',baseline.toLowerCase())).toBe(true)
    expect(matchesTerm(save,'custom','')).toBe(false)
    const edit = catalog.terms.find(row => row.key === 'common.edit')!
    expect(matchesTerm(edit,'custom','override')).toBe(true)
    expect(matchesTerm(edit,'all','common.edit')).toBe(true)
    expect(matchesTerm(edit,'all','编辑')).toBe(false)
  }
})
it('keeps the same term and edit action when the bundle dialog switches between desktop columns and phone cards', async () => {
  draftService()
  const observers = new Set<ResizeObserverCallback>()
  vi.stubGlobal('ResizeObserver', class {
    constructor(private callback: ResizeObserverCallback) {}
    observe(target: Element) { if (target.matches('.term-list')) observers.add(this.callback) }
    disconnect() { observers.delete(this.callback) }
    unobserve(target: Element) { if (target.matches('.term-list')) observers.delete(this.callback) }
  })
  const view = mount(BundleEditor, {attachTo:document.body, global, props:{code:'en-US', languages:bundleLanguages}})
  try {
    await flushPromises()
    await view.get('.bundle-tools input').setValue('common.save')
    const table = view.get<HTMLElement>('.term-list').element
    const resize = async (viewport: number, width: number) => {
      vi.stubGlobal('innerWidth', viewport)
      vi.stubGlobal('innerHeight', viewport === 390 ? 844 : 1080)
      const rect = new DOMRect(0, 100, width, 360)
      table.getBoundingClientRect = () => rect
      table.getClientRects = () => [rect] as unknown as DOMRectList
      const size = [{ inlineSize: width, blockSize: rect.height }]
      const entry: ResizeObserverEntry = { target:table, contentRect:rect, borderBoxSize:size, contentBoxSize:size, devicePixelContentBoxSize:size }
      for (const callback of observers) callback([entry], {} as ResizeObserver)
      window.dispatchEvent(new Event('resize'))
      await vi.waitFor(() => {
        expect(table.classList.contains('record-list')).toBe(viewport === 390)
        expect(view.find('.translation-grid').exists()).toBe(viewport === 390)
      }, {interval:10})
      const row = view.get('[data-key="common.save"]')
      expect(row.get('[data-code="en-US"]').text()).toBe('Save')
      expect(row.get('[data-code="zh-CN"]').text()).toBe('保存')
      for (const locale of ['en-US', 'zh-CN']) {
        const value = row.get('.translation-value[data-code="' + locale + '"]')
        expect(value.element.closest('.truncate,.t-text-ellipsis')).toBeNull()
        expect(tableColumn(view,viewport === 390 ? 'translations' : 'lang-' + locale).ellipsis).toBe(false)
      }
      expect(row.findAll('.term-actions button').map(actionName)).toEqual([t('common.edit')])
      expect(row.get('.term-actions button').attributes('disabled')).toBeUndefined()
    }
    await resize(1920, 1000)
    await resize(390, 320)
    await resize(1920, 1000)
    await view.get('[data-key="common.save"] .term-actions button').trigger('click')
    expect(view.get('.term-editor .mono').text()).toBe('common.save')
  } finally { view.unmount() }
})

it('enables single-key reset only for overriddenKeys and reuses the new bundle version for whole-bundle reset', async () => {
  const store = useSessionStore()
  store.current = {...store.current!, tenantId:'20', isSuperAdmin:false, tenant:{...store.tenant!,id:'20'}}
  localeState.code = 'zh-CN'
  const draft = { code:'en-US', version:11, canReset:true, isOverridden:true, overriddenKeys:['common.save','common.edit'],
    texts:{'common.save':'Submit changes','common.edit':'Modify'} }
  const restored = {...draft,version:12,overriddenKeys:['common.edit'],texts:{'common.edit':'Modify'}}
  api.mockImplementation(async (url, opts) => {
    if (url === '/languages/en-US/draft') return draft
    if (url === '/languages/en-US/bundle/reset') return opts?.query.key ? restored
      : {...restored, version:13, canReset:false, isOverridden:false, overriddenKeys:[], texts:{}}
    throw new Error('Unexpected request ' + url)
  })
  const view = mount(BundleEditor,{global,props:{ code:'en-US',languages:[bundleLanguages[0]] }})
  try {
    await flushPromises()
    const {click,input} = bundleControls(view)
    const reset = () => view.get<HTMLButtonElement>('[data-language="en-US"] button')
    const all = () => button(view,'workspace.reset')
    expect(all().attributes('disabled')).toBeUndefined()
    await view.get('.bundle-tools input').setValue('common.cancel')
    await click('common.edit')
    expect(reset().element.disabled).toBe(true)
    await reset().trigger('click')
    expect(dialogs.confirmAction).not.toHaveBeenCalled()
    await click('common.cancel')
    await view.get('.bundle-tools input').setValue('common.save')
    await click('common.edit')
    expect(reset().element.disabled).toBe(false)
    await reset().trigger('click')
    await flushPromises()
    expect(api).toHaveBeenLastCalledWith('/languages/en-US/bundle/reset',{method:'POST',query:{key:'common.save',version:11}})
    expect(reset().element.disabled).toBe(true)
    expect(input('en-US').element.value).toBe('Save')
    await click('common.cancel')
    await all().trigger('click')
    await flushPromises()
    expect(api).toHaveBeenLastCalledWith('/languages/en-US/bundle/reset',{method:'POST',query:{version:12}})
    expect(all().attributes('disabled')).toBeDefined()
    expect(api.mock.calls.filter(([url]) => url.endsWith('/draft'))).toHaveLength(1)
  } finally { view.unmount() }
})

it('filters paginated drafts and offers editing without bulk restore',async()=>{
  const {drafts,writes}=draftService()
  drafts['en-US'].texts={'common.save':'Submit changes','common.edit':'Modify'}
  drafts['zh-CN'].texts={'common.save':'立即保存'}
  const confirm=vi.spyOn(dialogs, 'confirmAction').mockRejectedValueOnce('cancel')
    .mockResolvedValue(undefined)
  const view = mount(BundleEditor,{global,props:{code:'en-US',languages:bundleLanguages}})
  await flushPromises()
  expect(view.findAll('.term-row')).toHaveLength(20)
  expect(view.get('thead .focused').text()).toBe('English (en-US)')
  expect(view.find('.bundle-top + .bundle-embedded').exists()).toBe(true)
  expect(view.find('.bundle-panel.panel').exists()).toBe(false)
  expect(view.find('.translation-grid').exists()).toBe(false)
  await view.get('button[data-status=custom]').trigger('click')
  expect(view.findAll('.term-row')).toHaveLength(2)
  await view.get('.bundle-tools input').setValue('submit changes')
  expect(view.findAll('.term-row')).toHaveLength(1)
  expect(view.findAll('.term-actions button').map(actionName)).toEqual([t('common.edit')])
  const {click,input}=bundleControls(view)
  await click('common.edit')
  expect(view.get('.term-editor .mono').text()).toBe('common.save')
  expect(input('en-US').element.value).toBe('Submit changes')
  await click('common.cancel')
  expect(writes).toHaveLength(0)
  expect(confirm).not.toHaveBeenCalled()
  expect(view.get('[data-code="en-US"]').text()).toBe('Submit changes')
  view.unmount()
})
it('guards unsaved multilingual edits on tab changes without additional requests on cancel',async()=>{
  const confirm=vi.spyOn(dialogs, 'confirmAction').mockRejectedValueOnce('cancel')
    .mockResolvedValue(undefined)
  api.mockImplementation(async path => path === '/languages'
    ? page(...original,{code:'ja-JP',name:'Japanese',active:true},{code:'fr',name:'French',active:false})
    : path.endsWith('/draft') ? {version:3,texts:{'common.save':'Override'}} : page())
  const view = mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  expect(view.find('.bundle-top .t-select__wrap').exists()).toBe(false)
  expect(view.get('.page-heading > h1 + .page-section-tabs + .heading-actions').text()).toBe(t('common.refresh'))
  expect(view.get('.bundle-tools .toolbar-actions .t-button--theme-primary').text()).toContain(t('wave.addKey'))
  expect(view.find('.bundle-tools .toolbar-actions .publish').exists()).toBe(true)
  expect(view.find('.page-heading .bundle-top').exists()).toBe(false)
  expect(view.find('.bundle-panel.panel > .toolbar + .term-list + list-pagination-stub').exists()).toBe(true)
  const reads=['/languages','/languages/zh-CN/draft','/languages/en-US/draft','/languages/ja-JP/draft']
  const {click,input}=bundleControls(view)
  await view.get('[data-key="common.save"] .term-actions button').trigger('click')
  await input('ja-JP').setValue('保存')
  await click('bundle.business')
  expect(api.mock.calls.map(call=>call[0])).toEqual(reads)
  expect(input('ja-JP').element.value).toBe('保存')
  await click('bundle.business')
  expect(confirm).toHaveBeenCalledTimes(2)
  expect(api.mock.calls.map(call=>call[0])).toEqual([...reads,'/lang-texts'])
  expect(view.get('.toolbar .toolbar-actions').text()).toBe(t('common.add'))
  expect(view.find('.toolbar .toolbar').exists()).toBe(false)
  expect(view.get('.page-heading .heading-actions').text()).not.toContain(t('common.add'))
  expect(localeState.code).toBe('en-US')
  view.unmount()
})

it('refreshes the language drafts from the shared heading and keeps actions for non-tabbed settings in the heading',async()=>{
  api.mockImplementation(async path=>path==='/languages'?page(...original):path.endsWith('/draft')?{version:3,texts:{}}:page())
  const view=mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  const reads=api.mock.calls.map(call=>call[0])
  expect(reads).toContain('/languages/zh-CN/draft')
  await view.get('.heading-actions button').trigger('click')
  await flushPromises()
  expect(api.mock.calls.map(call=>call[0])).toEqual([...reads,...reads])
  view.unmount()
  const plain=mount(SettingsPage,{global,props:{resource:'languages'}})
  await flushPromises()
  expect(plain.find('.page-section-tabs').exists()).toBe(false)
  expect(plain.get('.heading-actions .t-button--theme-primary').text()).toBe(t('common.add'))
  expect(plain.find('.toolbar-actions').exists()).toBe(false)
  plain.unmount()
})

it('rejects empty, invalid, built-in and server keys and preserves filters on cancel',async()=>{
  api.mockImplementation(async path => path === '/languages' ? page(...original) : {version:1,texts:{'sales.title':'Orders'}})
  const view = mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  await view.get('.bundle-tools input').setValue('orders')
  await button(view,'wave.addKey').trigger('click')
  expect(view.get('.term-editor').text()).toContain('English (en-US)')
  await view.get('.term-editor textarea').setValue('  ')
  await button(view,'form.confirm').trigger('click')
  expect(view.findAll('.term-editor [role=alert]')).toHaveLength(2)
  await view.get('textarea').setValue('Draft')
  for (const key of ['1bad','bad..key','bad.constructor','x'.repeat(161),'common.save',' sales.title ']) {
    await view.get('.term-editor input').setValue(key)
    await button(view,'form.confirm').trigger('click')
    expect(view.get('.term-editor [role=alert]').text()).toBe(t(
      key.includes('save') || key.includes('sales') ? 'bundle.duplicateKey' : 'bundle.invalidKey'))
  }
  await button(view,'common.cancel').trigger('click')
  expect(view.get<HTMLInputElement>('.bundle-tools input').element.value).toBe('orders')
  expect(view.get('[data-key="sales.title"] [data-code="en-US"]').text()).toBe('Orders')
  expect(api).toHaveBeenCalledTimes(3)
  view.unmount()
})

it('allows translating a read-only enum through the business translations tab',async()=>{
  const {view,chooseField,submit}=await translations(undefined,true,true)
  await chooseField('translation.type','SysDictData')
  await chooseField('facet.types',groupId)
  await chooseField('translation.item',targetId)
  await chooseField('translation.language','en-US')
  await submit()
  expect(api).toHaveBeenCalledWith('/lang-texts',{method:'POST',body:{
    entityName:'SysDictData',fieldName:'label',entityId:targetId,langCode:'en-US',content:'Updated',
  }})
  view.unmount()
})

const bundleLanguages = [
  { code:'en-US', name:'English', isDefault:true },
  { code:'zh-CN', name:'简体中文' },
  { code:'ja-JP', name:'日本語' },
]
const customKey = 'sales.customTitle'
function draftService() {
  const writes: {code:string;version:number;texts:Record<string,string>}[] = []
  const drafts: Record<string,{version:number;texts:Record<string,string>}> = {
    'zh-CN':{version:2,texts:{}},'en-US':{version:5,texts:{}},'ja-JP':{version:0,texts:{}},
    'fr':{version:1,texts:{'past.key':'Ancien'}},
  }
  const reject = new Set<string>()
  api.mockImplementation(async (path,options)=>{
    if (path === '/languages') return page(...bundleLanguages,{code:'fr',name:'French',active:false})
    const code = path.split('/')[2]
    const draft = drafts[code]
    if (options?.method === 'PUT') {
      const {version,texts} = options.body as typeof draft
      writes.push({code,version,texts})
      if (reject.has(code) || reject.has('PUT '+code) || version !== draft.version) throw new Error('Save failed')
      for (const [key,value] of Object.entries(texts)) {
        if (value) draft.texts[key] = value
        else delete draft.texts[key]
      }
      draft.version++
    } else if (reject.has(code)) throw new Error('Read failed')
    return structuredClone(draft)
  })
  return {writes,drafts,reject}
}
function bundleControls(view: VueWrapper) {
  const input = (code:string) => view.get<HTMLTextAreaElement>('[data-language="'+code+'"] textarea')
  const click = async (key:string) => { await button(view,key).trigger('click'); await flushPromises() }
  const row = () => view.get('[data-key="'+customKey+'"]')
  const search = () => view.get('.bundle-tools input').setValue(customKey)
  return {input,click,row,search}
}

it('requires Chinese, saves with independent versions and groups all translations with overlapping statuses',async()=>{
  const {writes}=draftService()
  const view=mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  const {input,click,row,search}=bundleControls(view)
  await click('wave.addKey')
  expect(view.findAll('[data-language]').map(el=>el.attributes('data-language'))).toEqual(['zh-CN','en-US','ja-JP'])
  await view.get('.term-editor input').setValue(' '+customKey+' ')
  await input('en-US').setValue('Orders')
  await click('form.confirm')
  expect(view.get('.term-editor [role=alert]').text()).toContain('zh-CN')
  expect(writes).toHaveLength(0)
  await input('zh-CN').setValue(' 订单\n列表 ')
  await click('form.confirm')
  expect(writes).toEqual([
    {code:'zh-CN',version:2,texts:{[customKey]:'订单\n列表'}},
    {code:'en-US',version:5,texts:{[customKey]:'Orders'}},
  ])
  expect(row().classes()).toContain('highlighted')
  expect(view.findAll('.term-matrix thead th').map(cell=>cell.text())).toEqual([
    t('wave.term'),t('bundle.translations'),t('common.status'),t('common.actions'),
  ])
  expect(row().findAll('td')).toHaveLength(4)
  expect(row().get('[role=rowheader]').text()).toBe(customKey)
  expect(row().findAll('.translations .language-code').map(el=>el.text())).toEqual(['zh-CN','en-US','ja-JP'])
  expect(row().findAll('.language-code.custom')).toHaveLength(2)
  expect(row().findAll('.term-state [data-status]').map(item=>item.attributes('data-status'))).toEqual(['custom','missing'])
  expect(row().get('[data-code="en-US"]').text()).toBe('Orders')
  await view.get('button[data-status=missing]').trigger('click')
  await search()
  expect(row().get('[data-code="ja-JP"]').text()).toBe(t('bundle.missing'))
  expect(row().get('[data-code="zh-CN"]').text()).toBe('订单\n列表')
  await click('common.edit')
  expect(input('zh-CN').element.value).toBe('订单\n列表')
  expect(input('en-US').element.value).toBe('Orders')
  expect(input('ja-JP').element.value).toBe('')
  await input('en-US').setValue('List')
  await input('ja-JP').setValue('一覧')
  await click('form.confirm')
  expect(writes.slice(2)).toEqual([
    {code:'en-US',version:6,texts:{[customKey]:'List'}},
    {code:'ja-JP',version:0,texts:{[customKey]:'一覧'}},
  ])
  expect(view.find('.term-row').exists()).toBe(false)
  await view.get('button[data-status=custom]').trigger('click')
  for (const text of ['订单','LIST','一覧']) {
    await view.get('.bundle-tools input').setValue(text)
    expect(row().get('[data-code="ja-JP"]').text()).toBe('一覧')
    expect(row().find('[data-status=missing]').exists()).toBe(false)
  }
  view.unmount()
})

it('clears only the selected translation, then confirms deletion across drafts with no built-in delete',async()=>{
  const {drafts,writes}=draftService()
  drafts['zh-CN'].texts[customKey]='订单'
  drafts['en-US'].texts[customKey]='Orders'
  drafts['ja-JP'].texts[customKey]='注文'
  drafts.fr.texts[customKey]='Commandes'
  const confirm=vi.spyOn(dialogs, 'confirmAction').mockRejectedValueOnce('cancel')
    .mockResolvedValue(undefined)
  const view=mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  const {input,click,row,search}=bundleControls(view)
  await view.get('.bundle-tools input').setValue('common.save')
  expect(view.get('[data-key="common.save"]').findAll('button').map(actionName)).not.toContain(t('bundle.deleteKey'))
  await search()
  await click('common.edit')
  await input('en-US').setValue('')
  await click('form.confirm')
  expect(row().get('[data-code="en-US"]').text()).toBe(t('bundle.missing'))
  expect(writes).toEqual([{code:'en-US',version:5,texts:{[customKey]:''}}])
  expect(drafts['zh-CN'].texts[customKey]).toBe('订单')
  expect(row().findAll('button').map(actionName)).not.toContain(t('bundle.clear'))
  await click('bundle.deleteKey')
  expect(writes).toHaveLength(1)
  await click('bundle.deleteKey')
  expect(confirm).toHaveBeenCalledTimes(2)
  expect(writes.slice(1).map(w=>w.code).sort()).toEqual(['fr','ja-JP','zh-CN'])
  expect(writes.every(w=>w.texts[customKey]==='')).toBe(true)
  await search()
  expect(view.find('.term-row').exists()).toBe(false)
  view.unmount()
})

it('falls back to the default language and retries only the failed draft without losing input',async()=>{
  const {writes,reject}=draftService()
  const view=mount(BundleEditor,{global,props:{code:'ja-JP',languages:bundleLanguages.filter(l=>l.code!=='zh-CN')}})
  await flushPromises()
  const {input,click,row}=bundleControls(view)
  await click('wave.addKey')
  await view.get('.term-editor input').setValue(customKey)
  await input('ja-JP').setValue('注文')
  await click('form.confirm')
  expect(view.get('[role=alert]').text()).toContain('en-US')
  await input('en-US').setValue('Orders')
  reject.add('ja-JP')
  await click('form.confirm')
  expect(view.get('[role=alert]').text()).toContain('en-US')
  expect(view.get('[role=alert]').text()).toContain('ja-JP')
  expect(input('en-US').element.disabled).toBe(true)
  expect(input('ja-JP').element.value).toBe('注文')
  reject.clear()
  await click('form.confirm')
  expect(writes.map(w=>w.code)).toEqual(['en-US','ja-JP','ja-JP'])
  expect(row().get('[data-code="en-US"]').text()).toBe('Orders')
  view.unmount()
})

it('survives a failed sibling read and checks keys from other and inactive languages before creation',async()=>{
  const {reject,drafts,writes}=draftService()
  drafts['ja-JP'].texts[customKey]='注文'
  reject.add('ja-JP')
  const view=mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  const {input,click}=bundleControls(view)
  expect(view.get('[data-code="en-US"]').text()).not.toBe('')
  expect(view.text()).toContain(t('bundle.incomplete'))
  reject.clear()
  await click('common.retry')
  await click('wave.addKey')
  await input('zh-CN').setValue('其他')
  for (const key of [customKey,'past.key']) {
    await view.get('.term-editor input').setValue(key)
    await click('form.confirm')
    expect(view.get('[role=alert]').text()).toBe(t('bundle.duplicateKey'))
  }
  expect(writes).toHaveLength(0)
  view.unmount()
})

it('retries an incomplete delete even if only a disabled language still contains the key',async()=>{
  const {drafts,writes,reject}=draftService()
  drafts['zh-CN'].texts[customKey]='订单'
  drafts.fr.texts[customKey]='Commandes'
  reject.add('PUT fr')
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  const view=mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  const {click,search}=bundleControls(view)
  await search()
  await click('bundle.deleteKey')
  expect(view.find('.term-row').exists()).toBe(false)
  expect(view.get('[role=alert]').text()).toContain('fr')
  reject.clear()
  await click('common.retry')
  expect(writes.map(w=>w.code)).toEqual(['zh-CN','fr','fr'])
  expect(Object.hasOwn(drafts.fr.texts,customKey)).toBe(false)
  expect(view.find('[role=alert]').exists()).toBe(false)
  view.unmount()
})

it('fills the only missing English key, then restores a built-in override without touching the other languages',async()=>{
  const {drafts,writes}=draftService()
  drafts['zh-CN'].texts[customKey]='订单'
  drafts['en-US'].texts['common.save']='Submit'
  const view=mount(BundleEditor,{global,props:{code:'en-US',languages:bundleLanguages.slice(0,2)}})
  await flushPromises()
  const {click,input,search}=bundleControls(view)
  await view.get('button[data-status=missing]').trigger('click')
  expect(view.get('button[data-status=missing] strong').text()).toBe('1')
  await search()
  await click('common.edit')
  await input('en-US').setValue('Orders')
  await click('form.confirm')
  expect(view.get('button[data-status=missing] strong').text()).toBe('0')
  await view.get('button[data-status=custom]').trigger('click')
  await view.get('.bundle-tools input').setValue('common.save')
  await click('common.edit')
  expect(input('zh-CN').element.value).toBe('保存')
  expect(input('en-US').element.value).toBe('Submit')
  expect(view.find('[data-language="en-US"] button').exists()).toBe(false)
  await input('en-US').setValue('Save')
  expect(input('en-US').element.value).toBe('Save')
  await click('form.confirm')
  expect(writes).toEqual([
    {code:'en-US',version:5,texts:{[customKey]:'Orders'}},
    {code:'en-US',version:6,texts:{'common.save':''}},
  ])
  view.unmount()
})

it('publishes only changed languages including cleared drafts and retries just the failed language',async()=>{
  const confirm=vi.spyOn(dialogs, 'confirmAction').mockRejectedValueOnce('cancel')
    .mockResolvedValue(undefined)
  const sent: [string,unknown][]=[]
  api.mockImplementation(async (path,options)=>{
    if (path === '/languages') return page(...bundleLanguages)
    const code=path.split('/')[2]
    const live={publishedVersion:2,version:2,texts:{'common.save':'old'}}
    if (path.endsWith('/bundle')) return live
    const version=code==='zh-CN'?10:7
    const texts=code==='en-US'?{}:code==='ja-JP'?live.texts:{'common.save':'新译文'}
    if (path.endsWith('/publish')) {
      sent.push([code,options?.body])
      if (code==='en-US' && sent.length===2) throw new Error('Unavailable')
      return {version:version+1,publishedVersion:3,texts}
    }
    return {version,publishedVersion:2,texts}
  })
  const view=mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  const publish=async()=>{await view.get('button.publish').trigger('click');await flushPromises()}
  expect(view.get('button.publish').text()).toContain('(2)')
  expect(view.get('.pending-names').text()).not.toContain('ja-JP')
  await publish()
  expect(sent).toEqual([])
  expect(confirm.mock.calls[0][0]).toContain('English (en-US)')
  await publish()
  expect(sent).toEqual([['zh-CN',{version:10}],['en-US',{version:7}]])
  expect(view.get('[role=alert]').text()).toContain('en-US')
  expect(view.get('button.publish').text()).toContain('(1)')
  await publish()
  expect(sent.slice(2)).toEqual([['en-US',{version:7}]])
  expect(view.get('button.publish').attributes('disabled')).toBeDefined()
  expect(view.find('[role=alert]').exists()).toBe(false)
  view.unmount()
})

it('keeps a draft readable but excludes it from publishing until the live translations can be checked',async()=>{
  let offline = true
  api.mockImplementation(async path=>{
    if (path.endsWith('/bundle')) {
      if (offline) throw new Error('Offline')
      return {publishedVersion:1,version:1,texts:{}}
    }
    return {publishedVersion:1,version:4,texts:{'common.save':'Save now'}}
  })
  const view=mount(BundleEditor,{global,props:{code:'en-US'}})
  await flushPromises()
  expect(view.get('[data-code="en-US"]').text()).toBe('Save now')
  expect(view.get('button.publish').attributes('disabled')).toBeDefined()
  expect(view.get('[role=alert]').text()).toContain('en-US')
  offline=false
  await bundleControls(view).click('common.retry')
  expect(view.get('button.publish').text()).toContain('(1)')
  expect(view.find('[role=alert]').exists()).toBe(false)
  view.unmount()
})

it('uses the shared empty state when no keys are missing and removes it after clearing the filter',async()=>{
  api.mockImplementation(async path=>path==='/languages' ? page(...original) : path==='/lang-texts' ? page() : {version:1,texts:{}})
  const view=mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  await view.get('button[data-status=missing]').trigger('click')
  expect(view.get('.term-list .table-empty').text()).toBe('No data')
  expect(view.find('.term-list .table-empty-icon').exists()).toBe(true)
  await view.get('button[data-status=all]').trigger('click')
  expect(view.find('.term-list .table-empty').exists()).toBe(false)
  expect(view.find('.term-row').exists()).toBe(true)
  await button(view,'bundle.business').trigger('click')
  await flushPromises()
  expect(view.get('.t-table__empty .table-empty').text()).toBe('No data')
  expect(view.find('.t-table__empty .table-empty-icon').exists()).toBe(true)
  view.unmount()
})

it.each([2,3,7])('keeps four columns and matches the editor order for %i active languages',async n=>{
  const active = [...bundleLanguages, ...['de','it','ar','ko'].map(code=>({code,name:code}))].slice(0,n)
  api.mockImplementation(async path=>path==='/languages' ? page(...active) : {version:1,texts:{}})
  const view=mount(SettingsPage,{global,props:{resource:'lang-texts'}})
  await flushPromises()
  const codes=view.get('.term-row').findAll('.language-code').map(el=>el.text())
  expect(codes).toHaveLength(n)
  expect(view.findAll('.term-matrix thead th')).toHaveLength(4)
  expect(view.get('.term-row').findAll('td')).toHaveLength(4)
  await view.get('.term-row .term-actions button').trigger('click')
  expect(view.findAll('[data-language]').map(el=>el.attributes('data-language'))).toEqual(codes)
  view.unmount()
})

it.each(['zh-CN','en-US'])('localizes built-in parameter groups and preserves custom names (%s)', code => {
  localeState.code = code
  for (const group of ['auth','security','captcha','branding','site','web','tenant','org','localization','dict',
    'watermark','region','notice','notification','mail','oa','file','excel','pagination','print','report','codegen','log_archive']) {
    const display = parameterGroupLabel(group)
    expect(display, group).not.toBe(group)
    expect(display, group).not.toMatch(/\.|^—$/)
  }
  expect(parameterGroupLabel('site')).not.toBe(parameterGroupLabel('branding'))
  expect(parameterGroupLabel('tenant.custom')).toBe('tenant.custom')
  expect(parameterGroupLabel('constructor')).toBe('constructor')
  expect(parameterGroupLabel('   ')).toBe('—')
})

it('uses file visibility names and keeps technical columns hidden in the default file list',async () => {
  const details = { id, originalName:'memo.txt', sizeBytes:20, visibility:'PRIVATE', contentType:'text/plain', sha256:'secret-digest' }
  const session = useSessionStore()
  session.dicts.file_visibility = [{ value:'PRIVATE', label:'Visible only to me' }]
  api.mockImplementation(async path=> path === '/files' ? page(details) : { users:[], orgs:[], maxFileBytes:60 })
  const view = mount(SettingsPage, { global, props:{resource:'files'} })
  await flushPromises()
  expect(view.get('.responsive-table').text()).toContain('Visible only to me')
  expect(view.get('.responsive-table').text()).not.toMatch(/PRIVATE|text\/plain|secret-digest/)
  session.dicts = { ...session.dicts, file_visibility:[] }
  await flushPromises()
  expect(view.get('.responsive-table').text()).not.toMatch(/Visible only to me|PRIVATE|wave\.PRIVATE/)
  view.unmount()
})
