import { Dropdown as TDropdown, MessagePlugin } from 'tdesign-vue-next'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import * as dialogs from '../src/components/confirmAction'
import { tableColumn, selectOptions } from './controlQueries'
import { chooseFormat, actionName, clickAction } from './rowActions'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { DOMWrapper, enableAutoUnmount, flushPromises, mount, RouterLinkStub, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { request, saveBlob, type Row } from '../src/utils/apiClient'
import { adminRoutes } from '../src/router/adminRouteRegistry'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import { activeLanguages } from '../src/modules/configuration/composables/activeLanguagesStore'
import { createMemoryHistory, createRouter } from 'vue-router'
import ProfilePage from '../src/modules/tenancy/pages/ProfilePage.vue'
import { CropperCanvas, CropperImage } from 'cropperjs'
import ProfileAvatar from '../src/modules/tenancy/components/ProfileAvatar.vue'
import DirectoryPage from '../src/modules/organization/pages/DirectoryPage.vue'
import FeatureGrants from '../src/modules/tenancy/components/FeatureGrants.vue'
import RoleMembers from '../src/modules/organization/components/RoleMembers.vue'
import SiteSettings from '../src/modules/configuration/pages/SiteSettingsPage.vue'
import { appearance, changeAppearance } from '../src/appearance/useAppearance'
import RecordEditor from '../src/modules/organization/components/RecordEditor.vue'
import SysDict from '../src/components/SysDict.vue'
import TreeTitle from '../src/modules/organization/components/TreeTitle.vue'
import ImportCsvDialog from '../src/modules/organization/components/ImportCsvDialog.vue'
import CacheGroups from '../src/modules/operations/pages/CacheGroupsPage.vue'
import EventLogPage from '../src/modules/operations/pages/EventLogPage.vue'
import InterfaceDocs from '../src/modules/operations/pages/InterfaceDocsPage.vue'
import NoticeFiles from '../src/modules/collaboration/components/NoticeFiles.vue'
import SettingsPage from '../src/modules/configuration/pages/SettingsPage.vue'
import AdaptiveTable from '../src/components/AdaptiveTable'
import RecordExport from '../src/components/RecordExport.vue'
import DynamicFormDialog from '../src/components/DynamicFormDialog.vue'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(), saveBlob: vi.fn(),
  collectPaginatedItems: async (get:(p:number,size:number)=>Promise<{ items:unknown[] }>) => (await get(1,100)).items,
  readPaginationConfiguration: () => ({ defaultSize:20, maxSize:100, sizes:[20,50,100] }),
}))
const api = vi.mocked(request as (path:string, options?:Row) => Promise<unknown>)
const id = '1234567890123456789'
const page = (...items:Row[]) => ({ items, total:items.length, page:1, pageSize:20 })
const dialog = { props:['modelValue'],template:'<div v-if="modelValue" class="modal"><slot/><slot name="footer"/></div>' }
const global = { stubs:{ TableRightToolbar:true, ListPagination:true, PageDialog:dialog, RouterLink:RouterLinkStub } }

function button(view: VueWrapper, key:string) {
  const found = view.findAll('button').find(b => actionName(b) === t(key))
  if (!found) throw new Error(key + ' missing')
  return found
}
async function click(view:VueWrapper, key:string) {
  await button(view,key).trigger('click')
  await flushPromises()
}

enableAutoUnmount(afterEach)
function identity(permissions:string[], isSystem=true) {
  useSessionStore().current = { userId:'1', tenantId:isSystem?'0':id,isSuperAdmin:isSystem,tenant:{id:isSystem?'0':id}, permissions } as Identity
}
beforeEach(() => {
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  setActivePinia(createPinia())
  identity(['ops.view','ops.manage','system.tenants.manage','audit.view','system.packages.manage'])
  localeState.code = 'en-US'
  api.mockReset()
  vi.stubGlobal('matchMedia', () => ({ matches:false, addEventListener() {}, removeEventListener() {} }))
})
afterEach(() => {
  localeState.code = 'zh-CN'
  MessagePlugin.closeAll()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})
it('registers five single-context screens with explicit permission checks', () => {
  for (const path of ['tenant-packages','storage-configs','runtime-logs','cache-monitor','interface-docs']) {
    const route = adminRoutes.find(item => item.path === path)
    expect(route?.meta?.permission || route?.meta?.anyPermission).toBeTruthy()
  }
})
const tree = [{ id:'11',title:'Directory',menuType:'ROUTE',children:[{ id:'12',title:'People',menuType:'BUTTON' }] }]
it('edits a versioned feature package with no capacity fields', async () => {
  const row = { id, name:'Group', code:'pkg', menuIds:['11'], status:1, version:2, remark:'' }
  api.mockResolvedValueOnce(row).mockResolvedValueOnce(tree)
  const view = mount(RecordEditor,{global,props:{ resource:'tenant-packages',target:row }})
  await flushPromises()
  await view.get('[data-menu-id="12"] input').setValue(true)
  await view.get('form').trigger('submit')
  expect(api).toHaveBeenLastCalledWith('/tenant-packages/'+id,{method:'PUT',body:{
    code:'pkg',name:'Group',status:1,version:2,remark:null,menuIds:['11','12'],
  }})
})
it('waits for the grant tree before mounting the panel and supports retry after a failed read', async () => {
  let release!: () => void
  const loading = new Promise<void>(resolve => { release = resolve })
  let failed = true
  api.mockImplementation(async url => {
    if (url.endsWith('grantable-menus')) {
      await loading
      if (failed) throw new Error('Menu unavailable')
      return tree
    }
    if (url.endsWith('/history') || url === '/tenant-packages') return page()
    return { version: 2, grantedMenuIds: [] }
  })
  const view = mount(FeatureGrants, {
    props: { id, name: 'Group' },
    global: { stubs: { ...global.stubs, PageDialog: false, teleport: true } },
  })
  try {
    await flushPromises()
    expect(view.find('.page-dialog').exists()).toBe(false)
    release()
    await flushPromises()
    expect(view.get('.t-alert').text()).toContain('Menu unavailable')
    failed = false
    await click(view, 'common.retry')
    expect(view.findAll('.page-dialog')).toHaveLength(1)
    expect(view.find('.grants').exists()).toBe(true)
  } finally { release(); view.unmount() }
})
it.each([null,undefined])('leaves grants unchecked for %s menu IDs', async grantedMenuIds => {
  api.mockImplementation(async url => {
    if (url.endsWith('grantable-menus')) return tree
    if (url.endsWith('/history') || url==='/tenant-packages') return page()
    return {version:2,grantedMenuIds}
  })
  const view=mount(FeatureGrants,{global,props:{id,name:'Customer'}})
  await flushPromises()
  expect(view.get<HTMLInputElement>('[data-menu-id="11"] input').element.checked).toBe(false)
  expect(view.get<HTMLInputElement>('[data-menu-id="12"] input').element.checked).toBe(false)
})
it('loads history and applies a package with a preview before saving grants', async () => {
  const path = '/tenants/'+id+'/feature-grants'
  const item = { id:'3', name:'Starter', code:'exhibition_application_suite', menuIds:['11'], status:1 }
  const original = { tenantId:id, grantedMenuIds:[], version:7 }
  api.mockImplementation(async (url,opts) => {
    if (url === path+'/preview') return {version:7,packageVersion:4,addedMenuIds:['11'],removedMenuIds:['12'],affectedUsers:2,affectedRoles:1}
    if (url.endsWith('/history')) return page({ id, beforeMenuIds:[], afterMenuIds:['12'], reason:'Approved' })
    if (url.endsWith('grantable-menus')) return tree
    if (url === '/tenant-packages') return page(item)
    return { ...original,...opts?.body }
  })
  const view = mount(FeatureGrants,{ global, props:{id,name:'Customer'} })
  await flushPromises()
  expect(view.find('.grant-history').exists()).toBe(false)
  const tabs = view.findAll('.grant-tabs .t-tabs__nav-item')
  await tabs[1].trigger('click')
  await flushPromises()
  expect(view.get('.grant-history').text()).toContain('Approved')
  await tabs[0].trigger('click')
  await flushPromises()
  expect(view.find('.grant-history').exists()).toBe(false)
  view.getComponent(AdaptiveSelect).vm.$emit('change','3')
  await flushPromises()
  const picker = view.getComponent(AdaptiveSelect)
  expect(picker.attributes('title')).toBe(item.name)
  expect(picker.get<HTMLInputElement>('input').element.value).toBe(item.name)
  expect(view.get<HTMLInputElement>('[data-menu-id="11"] input').element.checked).toBe(true)
  expect(view.get<HTMLInputElement>('[data-menu-id="12"] input').element.checked).toBe(false)
  await click(view,'common.save')
  expect(vi.mocked(dialogs.confirmAction).mock.calls[0][0]).toContain(t('platform.packages.switch',{before:t('platform.packages.none'),after:item.name}))
  expect(api).toHaveBeenCalledWith(path+'/preview',{method:'POST',body:expect.objectContaining({version:7,packageId:'3'})})
  expect(api).toHaveBeenCalledWith(path,{ method:'PUT',body:expect.objectContaining({version:7,packageVersion:4,confirmedRemovedMenuIds:['12'],packageId:'3',grantedMenuIds:['11']}) })
  expect(view.emitted('saved')).toHaveLength(1)
  await click(view,'platform.packages.unlink')
  await click(view,'common.save')
  expect(vi.mocked(dialogs.confirmAction).mock.calls[1][0]).toContain(t('platform.packages.switch',{before:item.name,after:t('platform.packages.none')}))
  expect(api).toHaveBeenCalledWith(path,{method:'PUT',body:expect.objectContaining({ packageId:null,grantedMenuIds:['11'] })})
})
it.each(['3', undefined])('omits unchanged package %s when only permissions change', async packageId => {
  api.mockImplementation(async (url,opts) => {
    if (url.endsWith('/preview')) return {version:1,addedMenuIds:['12'],removedMenuIds:[],affectedUsers:1,affectedRoles:1}
    if (url.endsWith('/history')) return page()
    if (url.endsWith('grantable-menus')) return tree
    if (url === '/tenant-packages') return page({id:'3',name:'Starter',status:1})
    return {version:1,packageId,grantedMenuIds:['11'],...opts?.body}
  })
  const view = mount(FeatureGrants,{global,props:{id,name:'Customer'}})
  await flushPromises()
  await view.get('[data-menu-id="12"] input').setValue(true)
  await click(view,'common.save')
  const message = vi.mocked(dialogs.confirmAction).mock.calls[0][0]
  expect(message).toContain('People')
  expect(message).not.toMatch(/→|Package change|\/\s*\//)
  expect(view.emitted('saved')).toHaveLength(1)
})
it.each([null,'','  ',' Approved '])('separates grant history metadata only for a nonempty reason (%s)', async reason => {
  const history = {id,packageId:'3',beforeMenuIds:[],afterMenuIds:['11'],reason}
  api.mockImplementation(async url => {
    if (url.endsWith('/history')) return page(history)
    if (url.endsWith('/history/'+id)) return history
    if (url.endsWith('grantable-menus')) return tree
    if (url === '/tenant-packages') return page({id:'3',name:'Starter',status:1})
    return {version:1,packageId:'3',grantedMenuIds:['11']}
  })
  const view = mount(FeatureGrants,{global,props:{id,name:'Customer'}})
  await flushPromises()
  await view.findAll('.grant-tabs .t-tabs__nav-item')[1].trigger('click')
  await flushPromises()
  expect(view.findAll('.grant-history .t-table tbody td')[5].text()).toBe(reason?.trim() || '—')
  await clickAction(view,t('common.detail'))
  const lines = view.get('.modal .modal').findAll('p').map(p=>p.text())
  expect(lines[1]).toBe(reason?.trim() ? 'Starter · Approved' : 'Starter')
  expect(lines[0]).not.toMatch(/^·|·$/)
})
it('lists, grants and revokes role members, excluding self', async () => {
  identity(['role.view','role.manage'],false)
  const members = ['11','12'].map(id => ({ id, accountType:777, account:'User'+id }))
  api.mockImplementation(async (url,opts) => url === '/orgs/tree' ? [] : opts?.method ? { updatedCount:2 } : page(...members))
  const view = mount(RoleMembers,{ global, props:{role:{id,name:'Sales'}} })
  await flushPromises()
  await click(view,'roles.users.add')
  expect(api.mock.calls.at(-1)?.[0]).toBe('/roles/'+id+'/candidate-users')
  for (const method of ['POST','DELETE']) {
    const select = view.getComponent(AdaptiveTable)
    select.vm.$emit('selection-change',members)
    await flushPromises()
    await view.findAll('button').find(b=>b.text().includes('(2)'))!.trigger('click')
    await flushPromises()
    expect(api).toHaveBeenCalledWith('/roles/'+id+'/users',{method,body:{userIds:['11','12']}})
  }
  expect(view.emitted('changed')).toHaveLength(2)
  view.getComponent(AdaptiveTable).vm.$emit('selection-change',[{id:'1',accountType:777}])
  await flushPromises()
  await view.findAll('button').find(b=>b.text().includes('(1)'))!.trigger('click')
  expect(dialogs.confirmAction).toHaveBeenCalledOnce()
})
it('keeps membership read only for role viewers', async () => {
  identity(['role.view'],false)
  api.mockResolvedValue(page({ id:'1',realName:'Owner' }))
  const view = mount(RoleMembers,{ global, props:{role:{id,name:'Sales'}} })
  await flushPromises()
  expect(view.text()).toContain('Owner')
  expect(view.text()).not.toContain(t('roles.users.add'))
  expect(view.findAll('button').some(b => actionName(b) === t('roles.users.revoke'))).toBe(false)
})
it('allows only clearable groups and uses the group code, never raw keys', async () => {
  api.mockResolvedValueOnce([{ groupCode:'auth', name:'Sessions', clearable:false },{ groupCode:'dict',name:'Dictionary',clearable:true }])
    .mockResolvedValueOnce({}).mockResolvedValueOnce({ deletedCount:5 }).mockResolvedValueOnce([]).mockResolvedValueOnce({})
  const view = mount(CacheGroups,{global})
  await flushPromises()
  const buttons = view.findAll('button').filter(b => actionName(b) === t('operations.cache.clear'))
  expect(buttons[0].attributes('disabled')).toBeDefined()
  await buttons[1].trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/ops/cache/clear',{ method:'POST',body:{groupCode:'dict'} })
  expect(api).toHaveBeenCalledTimes(5)
  expect(api).toHaveBeenCalledWith('/ops/cache/summary',expect.anything())
})
it('searches documentation by HTTP method, path and permission', async () => {
  api.mockResolvedValue([{ group:'API',items:[{ method:'GET',path:'/sample',summary:'Example',permissions:['user.view'] }] }])
  const view = mount(InterfaceDocs,{global})
  await flushPromises()
  const summary = tableColumn(view, 'summary')
  expect(Number(summary.minWidth)).toBeGreaterThanOrEqual(320)
  expect(summary.ellipsis).toBe(false)
  expect(tableColumn(view, 'permissions').ellipsis).toBe(false)
  expect(view.get('.panel > .toolbar .t-tag').text()).toContain('1')
  expect(view.get('.panel > .toolbar input').attributes('aria-label')).toBe(t('apiDocumentation.search'))
  expect(view.text()).toContain('/sample')
  await view.get('.panel input').setValue('POST')
  expect(view.text()).not.toContain('/sample')
})
it('retrieves and updates retention policy, then explicitly runs archive', async () => {
  const policy = { version:1,auditRetentionDays:60,runtimeRetentionDays:7,autoArchiveEnabled:true,
    openApiRetentionDays:45,taskRetentionDays:30,auditEnabled:true,runtimeEnabled:true,openApiEnabled:false,taskEnabled:true,runAt:'04:10' }
  api.mockImplementation(async path => path.endsWith('settings') ? policy : path.endsWith('limits') ?
    {minDays:2,maxDays:360,timeZone:'Asia/Shanghai',batchSize:100,maxRunSeconds:30,sources:['AUDIT','RUNTIME','OPEN_API','TASK']} : page())
  const view = mount(EventLogPage,{global})
  await flushPromises()
  await click(view,'audit.archiveSettings')
  expect(view.text()).toContain('Asia/Shanghai')
  expect(view.text()).toContain(['task.auditCount','audit.runtime.title','task.openApiCount','task.taskCount'].map(key=>t(key)).join(' / '))
  expect(view.text()).not.toContain('AUDIT / RUNTIME / OPEN_API / TASK')
  expect(view.getComponent(DynamicFormDialog).props('fields').find(field => field.key === 'taskRetentionDays')).toMatchObject({ min:2,max:360 })
  await view.get('form.form-grid').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/audit/archive-settings',{method:'PUT',body:policy})
  await click(view,'monitor.archiveNow')
  expect(api).toHaveBeenCalledWith('/audit/archive-settings/run',{method:'POST'})
  expect(view.get('.modal').text()).toContain(t('common.close'))
})
it('restores the archive policy in place, validates the time range and leaves the schedule unchanged on blank input',async () => {
  identity(['ops.view','ops.manage','audit.view'],false)
  const policy = { version:6,auditRetentionDays:60,runtimeRetentionDays:7,autoArchiveEnabled:true,
    openApiRetentionDays:45,taskRetentionDays:30,auditEnabled:true,runtimeEnabled:true,openApiEnabled:false,taskEnabled:true,
    runAt:'04:10',isOverridden:true,canReset:true }
  api.mockImplementation(async path => path.endsWith('/reset') ? {...policy, version:8,runAt:'03:40',isOverridden:false,canReset:false}
    : path.endsWith('settings') ? policy : path.endsWith('limits') ? { minDays:2,maxDays:360,sources:[] } : page())
  const view = mount(EventLogPage,{global})
  await flushPromises()
  await click(view,'audit.archiveSettings')
  await click(view,'workspace.reset')
  expect(api).toHaveBeenCalledWith('/audit/archive-settings/reset',{method:'POST'})
  expect(button(view,'workspace.reset').attributes('disabled')).toBeDefined()
  const input = view.get<HTMLInputElement>('input[placeholder="HH:mm"]')
  expect(input.element.value).toBe('03:40')
  expect(input.element.required).toBe(false)
  await input.setValue('24:00')
  await view.get('form.form-grid').trigger('submit')
  await flushPromises()
  expect(view.text()).toContain(t('wave.runAtInvalid'))
  expect(api.mock.calls.some(([,opt]) => opt?.method === 'PUT')).toBe(false)
  await input.setValue('  ')
  await view.get('form.form-grid').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/audit/archive-settings',{method:'PUT',body:expect.objectContaining({version:8,runAt:null})})
})

it('restricts downloads to the notice attachment endpoint, even without file permissions', async () => {
  identity([],false)
  const blob = new Blob(['test'])
  api.mockResolvedValue(blob)
  const view = mount(NoticeFiles,{global,props:{noticeId:id,items:[{id:'15',originalName:'notes.pdf',sizeBytes:4}]}})
  await click(view,'common.download')
  expect(api).toHaveBeenLastCalledWith('/notices/'+id+'/attachments/15/download',{ blob:true })
  expect(saveBlob).toHaveBeenCalledWith(blob,'notes.pdf')
})
it.each(['languages','storage-configs','dict-items'] as const)('keeps the %s default until a confirmed change is saved and reloaded', async resource => {
  const language = resource === 'languages'
  const storage = resource === 'storage-configs'
  identity([language ? 'languages.manage' : storage ? 'settings.manage' : 'dict.manage'], language)
  const session = useSessionStore()
  const translations = vi.spyOn(session,'reloadTranslations').mockResolvedValue(undefined)
  const dictionaries = vi.spyOn(session,'reloadDictionaries').mockResolvedValue(undefined)
  const success = vi.spyOn(MessagePlugin,'success')
  const confirm = vi.mocked(dialogs.confirmAction).mockRejectedValueOnce('cancel')
  const original = activeLanguages.value
  const dictionary = { id:'41', isTenant:'Y', code:'orders' }
  const target = { id, version:7, isDefault:false, ...(language
    ? { name:'Français', code:'fr-FR', active:true, direction:'LTR', weekStart:1, decimalPoint:',', publishedVersion:11 }
    : storage ? { name:'Archive', provider:'LOCAL', status:1 }
      : { label:'Translated', value:'open', dictTypeId:dictionary.id, ownerScope:'TENANT', status:1, orderNo:0 }) }
  const path = '/' + resource
  let saved = false
  let attempts = 0
  let finish!: () => void
  api.mockImplementation(async (url, options) => {
    if (url === path) return page(
      {...target,id:'11',name:'Original',label:'Original',isDefault:!saved},
      {...target,isDefault:saved},
      {...target,id:'12',name:'Inactive',label:'Inactive',active:false,status:2})
    if (url === '/languages/active') return [{...target,isDefault:saved}]
    if (options?.method === 'PUT') {
      if (++attempts === 1) throw new Error('Rejected')
      await new Promise<void>(resolve => { finish = resolve })
      saved = true
      return {}
    }
    if (url === '/dict-items/'+id) return {...target, label:'Original label', tagType:'info', version:8}
    throw new Error('Unexpected request ' + url)
  })
  const view = resource === 'dict-items'
    ? mount(DirectoryPage,{global,attachTo:document.body,props:{resource,dictionary}})
    : mount(SettingsPage,{global,attachTo:document.body,props:{resource}})
  const radios = () => view.findAll<HTMLInputElement>('.row-default-radio input').map(node => node.element)
  const selected = () => radios().map(node => node.checked)
  const choose = async () => { radios()[1].click(); await flushPromises() }
  try {
    await flushPromises()
    expect(selected()).toEqual([true,false,false])
    expect(radios()[2].disabled).toBe(true)
    radios()[2].click()
    radios()[0].click()
    expect(confirm).not.toHaveBeenCalled()
    await choose()
    expect(attempts).toBe(0)
    expect(selected()).toEqual([true,false,false])
    await choose()
    expect(attempts).toBe(1)
    expect(selected()).toEqual([true,false,false])
    expect(success).not.toHaveBeenCalled()
    await choose()
    expect(radios().every(node => node.disabled)).toBe(true)
    expect(selected()).toEqual([true,false,false])
    await choose()
    expect(confirm).toHaveBeenCalledTimes(3)
    expect(attempts).toBe(2)
    finish()
    await flushPromises()
    expect(selected()).toEqual([false,true,false])
    expect(success).toHaveBeenCalledOnce()
    expect(api.mock.calls.filter(([url]) => url === path)).toHaveLength(2)
    if (storage) {
      expect(api).toHaveBeenCalledWith('/storage-configs/'+id+'/default',{method:'PUT'})
      expect(view.findAll('button').some(b => actionName(b) === t('storage.setDefault'))).toBe(false)
    } else if (language) {
      expect(api).toHaveBeenCalledWith('/languages/'+id,{method:'PUT',body:expect.objectContaining({
        version:7,isDefault:true,code:'fr-FR',active:true,direction:'LTR',weekStart:1,decimalPoint:',',
      })})
      expect(activeLanguages.value[0]).toMatchObject({code:'fr-FR',isDefault:true})
      expect(translations).toHaveBeenCalledOnce()
    } else {
      expect(api).toHaveBeenCalledWith('/dict-items/'+id,{method:'PUT',body:expect.objectContaining({
        version:7,isDefault:true,dictTypeId:'41',label:'Original label',status:1,tagType:'info',orderNo:0,
      })})
      expect(dictionaries).toHaveBeenCalledOnce()
    }
    identity(['languages.view','settings.view','dict.view'],language)
    await flushPromises()
    expect(radios().map(node => node.disabled)).toEqual([true,true,true])
    radios()[0].click()
    expect(confirm).toHaveBeenCalledTimes(3)
  } finally { activeLanguages.value = original }
})
it.each(['xlsx','csv'])('downloads a %s template and filtered export', async format => {
  const blob = new Blob(['response'])
  api.mockResolvedValue(blob)
  const view = mount(ImportCsvDialog,{global,props:{kind:'users'}})
  expect(view.get('.modal').attributes('title')).toBe('Import accounts')
  await chooseFormat(view,t(format === 'xlsx' ? 'sheets.template' : 'settings.template'))
  expect(api).toHaveBeenCalledWith('/org-imports/template',{query:{kind:'users',format},blob:true})
  const exp = mount(RecordExport,{global,props:{path:'/exports/users',name:'users',filters:{keyword:'demo'}}})
  await chooseFormat(exp,t(format === 'xlsx' ? 'sheets.excel' : 'reports.export'))
  expect(api).toHaveBeenCalledWith('/exports/users',{method:'POST',body:{keyword:'demo',format},blob:true})
  expect(saveBlob).toHaveBeenCalledWith(blob,'users.'+format)
})
it('blocks both export commands while disabled or awaiting the download', async () => {
  let finish!: (file: Blob) => void
  api.mockImplementationOnce(() => new Promise(resolve => { finish = resolve }))
  const view = mount(RecordExport,{global,props:{path:'/exports/users',name:'users',filters:{},disabled:true}})
  const menu = view.getComponent(TDropdown)
  const trigger = button(view,'common.export')
  expect(view.findAll('button')).toHaveLength(1)
  expect(trigger.attributes('disabled')).toBeDefined()
  expect(menu.props('disabled')).toBe(true)
  menu.props('options')![1].onClick!('csv', { e: new MouseEvent('click') })
  expect(api).not.toHaveBeenCalled()
  await view.setProps({disabled:false})
  await chooseFormat(view,t('sheets.excel'))
  expect(trigger.classes()).toContain('t-is-loading')
  expect(trigger.attributes('disabled')).toBeDefined()
  expect(menu.props('disabled')).toBe(true)
  menu.props('options')![1].onClick!('csv', { e: new MouseEvent('click') })
  expect(api).toHaveBeenCalledTimes(1)
  finish(new Blob())
  await flushPromises()
  expect(menu.props('disabled')).toBe(false)
  expect(trigger.attributes('disabled')).toBeUndefined()
})
it('unlocks a listed user with confirmation and refreshes',async () => {
  identity(['user.view','user.manage'],false)
  api.mockImplementation(async path => path === '/users' ? page({ id,realName:'Locked',accountType:777,lockedUntil:'2099-01-02T00:00:00Z' }) : [])
  const view = mount(DirectoryPage,{global,props:{ resource:'users' }})
  await flushPromises()
  const column = (prop: string) => tableColumn(view, prop)
  expect(view.get('.t-table thead').text()).toContain('Organization / Position')
  expect(column('updatedAt').width).toBe(154)
  localeState.code = 'zh-CN'
  await flushPromises()
  expect(view.get('.t-table thead').text()).toContain('所属组织 / 岗位')
  localeState.code = 'en-US'
  await flushPromises()
  await clickAction(view,t('accounts.unlock'))
  expect(api).toHaveBeenCalledWith('/users/'+id+'/unlock',{method:'POST'})
  expect(api.mock.calls.at(-1)?.[0]).toBe('/users')
})

it('sends only editable profile fields and updates the account name without overwriting the masked session phone',async () => {
  const router = createRouter({history:createMemoryHistory(),routes:[{path:'/account',component:ProfilePage}]})
  await router.push('/account')
  const store = useSessionStore()
  store.current = { ...store.current!, tenant:{...store.current!.tenant!,name:'Example'}, orgName:'Example', account:'alex' }
  store.current!.phone = '123****8901'
  const profile = {realName:'Alex',phone:'12345678901',nickName:'A',email:'alex@example.org',gender:2}
  api.mockResolvedValueOnce({...profile,userId:'1'}).mockResolvedValueOnce({...profile,realName:'Alexander'})
  const view = mount(ProfilePage,{global:{...global,plugins:[router]}})
  await flushPromises()
  expect(view.get('.account-identity-line').text()).toBe('Example · alex · Alex')
  store.current = { ...store.current!, orgName:'Research' }
  await flushPromises()
  expect(view.get('.account-identity-line').text()).toBe('Example · Research · alex · Alex')
  expect(view.findAll('.account-identity-line > .inline-block').map(part => part.text())).toEqual(['Example','· Research','· alex','· Alex'])
  const form = view.get('form')
  await form.get('input').setValue('Alexander')
  await form.trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/account/profile',{method:'PUT',body:{...profile,realName:'Alexander'}})
  await click(view,'profile.verify')
  expect(api).toHaveBeenLastCalledWith('/account/email',{method:'PUT',body:{email:profile.email}})
  expect(store.current?.gender).toBe(2)
  expect(store.current?.realName).toBe('Alexander')
  expect(store.current?.phone).toBe('123****8901')
  view.getComponent(ProfileAvatar).vm.$emit('saved','/api/v1/account/avatar/42')
  expect(store.current?.avatar).toBe('/api/v1/account/avatar/42')
  const passwordForm = view.findAll('form.form-grid')[1]
  const [password, repeat] = passwordForm.findAll('input[autocomplete="new-password"]')
  await password.setValue('local-password')
  await repeat.setValue('wrong-repeat')
  await passwordForm.trigger('submit')
  expect(passwordForm.get('[data-field=repeat] .field-error').text()).toBe(t('entry.mismatch'))
  expect(passwordForm.find('.t-alert').exists()).toBe(false)
  await repeat.setValue('local-password')
  expect(passwordForm.find('.field-error').exists()).toBe(false)
})
it.each([undefined,'31'])('uses Cropper gestures, exports a square avatar and releases its object URL for %s',async userId => {
  const revokeObjectURL = vi.fn()
  vi.stubGlobal('URL',class extends URL {
    static createObjectURL(){return 'blob:avatar'}
    static revokeObjectURL=revokeObjectURL
  })
  vi.spyOn(CropperImage.prototype,'$ready').mockResolvedValue(new Image())
  const zoom = vi.spyOn(CropperImage.prototype,'$zoom')
  const exportImage = vi.spyOn(CropperCanvas.prototype,'$toCanvas').mockResolvedValue(document.createElement('canvas'))
  vi.spyOn(HTMLCanvasElement.prototype,'toBlob').mockImplementation(fn => fn(new Blob(['png'],{type:'image/png'})))
  api.mockResolvedValue({avatarUrl:'/api/v1/account/avatar/42',fileId:'42'})
  const warnHandler=vi.fn()
  const view = mount(ProfileAvatar,{attachTo:document.body,global:{config:{warnHandler}},attrs:{class:'full-line'},props:{userId,name:'Alex',disabled:false}})
  expect(view.get('.photo').classes()).toContain('full-line')
  expect(button(view,'profile.clear').element.disabled).toBe(true)
  expect(warnHandler).not.toHaveBeenCalled()
  const input = view.get('input')
  Object.defineProperty(input.element,'files',{value:[new File(['x'],'test.png',{type:'image/png'})]})
  await input.trigger('change')
  await flushPromises()
  const crop = new DOMWrapper(document.body.querySelector<HTMLElement>('.t-dialog.page-dialog:has(cropper-canvas)')!)
  expect(crop.find('input[type=range]').exists()).toBe(false)
  expect(crop.get('cropper-image').attributes('src')).toBe('blob:avatar')
  expect(crop.find('cropper-image[scalable][translatable]').exists()).toBe(true)
  expect(crop.find('cropper-handle[action=move]').exists()).toBe(true)
  await crop.findAll('.t-dialog__body button')[1].trigger('click')
  expect(zoom).toHaveBeenCalledWith(0.1)
  await crop.get('button.t-button--theme-primary').trigger('click')
  await flushPromises()
  expect(api.mock.calls[0][0]).toBe(userId?'/users/31/avatar':'/account/avatar')
  expect(api.mock.calls[0][1]?.body.get('file').name).toBe('avatar.png')
  expect(view.emitted('saved')).toEqual([['/api/v1/account/avatar/42']])
  expect(exportImage).toHaveBeenCalledWith({width:384,height:384})
  expect(revokeObjectURL).toHaveBeenCalledWith('blob:avatar')
  expect(warnHandler).not.toHaveBeenCalled()
})
it('selects an existing attachment or uploads one without granting an audience access to the library', async () => {
  identity(['file.view','file.manage'],false)
  useSessionStore().current!.directPermissions=['file.manage']
  const item = {id:'3',originalName:'notes.pdf',sizeBytes:7}
  api.mockResolvedValueOnce({maxFileBytes:100}).mockResolvedValueOnce(page(item)).mockResolvedValueOnce(item)
  const view = mount(NoticeFiles,{global,props:{items:[],source:'BOTH'}})
  await click(view,'notice.chooseFile')
  const picker = view.get('.notice-file-picker')
  expect(picker.get('.responsive-table').text()).toContain(item.originalName)
  expect(picker.find('list-pagination-stub').exists()).toBe(true)
  await picker.get('.operation-column .t-button').trigger('click')
  expect(view.emitted('change')).toEqual([[[item]]])
  const input = view.get('input[type=file]')
  Object.defineProperty(input.element,'files',{value:[new File(['content'],'notes.pdf')]})
  await input.trigger('change')
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[0]).toBe('/files/upload')
  expect((api.mock.calls.at(-1)?.[1]?.body as FormData).get('bizType')).toBe('NOTICE_ATTACHMENT')
  expect(view.emitted('change')).toHaveLength(2)
})
it('exports the submitted filters, ignoring later unsubmitted text changes', async () => {
  identity(['position.view'],false)
  api.mockResolvedValue(page())
  const view = mount(DirectoryPage,{global,props:{resource:'positions'}})
  await flushPromises()
  await view.get('form input').setValue('alpha')
  await view.get('form').trigger('submit')
  await view.get('form input').setValue('beta')
  await chooseFormat(view,t('sheets.excel'))
  expect(api).toHaveBeenLastCalledWith('/exports/positions',{method:'POST',body:{keyword:'alpha',format:'xlsx'},blob:true})
})
it.each([['zh-CN','公告预约发布扫描'],['en-US','Scheduled notice publication']])('shows the same task in the runtime list and detail in %s', async (code,name) => {
  localeState.code = code
  useSessionStore().dicts.access_realm = [
    {value:'SYSTEM',label:code === 'zh-CN' ? '系统' : 'System'},
    {value:'TENANT',label:code === 'zh-CN' ? '企业' : 'Tenant'},
  ]
  const log = {id,logType:'RUNTIME',action:'SCHEDULED',resource:'notice_publish',detail:'SUCCESS'}
  api.mockImplementation(async url => url === '/audit/runtime-logs' ? page(log) : log)
  const view = mount(EventLogPage,{global,props:{runtime:true}})
  await flushPromises()
  expect(view.get('tbody .log-resource').text()).toBe(name)
  await clickAction(view,t('common.detail'))
  expect(view.get('.modal .log-resource').text()).toBe(name)
  expect(log.resource).toBe('notice_publish')
  const realm = view.findAllComponents(AdaptiveSelect).find(s=>s.props('placeholder')===t('wave.realm'))!
  expect(selectOptions(realm).map(o => o.label)).toEqual(
    code === 'zh-CN' ? ['系统','企业'] : ['System','Tenant'])
  useSessionStore().dicts = {access_realm:[{value:'TENANT',label:'Custom realm'}]}
  await flushPromises()
  expect(selectOptions(realm).map(o => o.label)).toEqual(['Custom realm'])
  view.unmount()
})
it('queries runtime logs with time and level filters without exposing audit export', async () => {
  api.mockResolvedValue(page())
  const view = mount(EventLogPage,{global,props:{runtime:true}})
  await flushPromises()
  const level = view.findAllComponents(SysDict).find(field=>field.props('code')==='log_level')!
  level.getComponent(AdaptiveSelect).vm.$emit('update:modelValue','ERROR')
  await view.get('form').trigger('submit')
  expect(api).toHaveBeenLastCalledWith('/audit/runtime-logs',{signal:expect.any(AbortSignal),query:expect.objectContaining({level:'ERROR'})})
  expect(view.text()).not.toContain(t('common.export'))
})

it.each([undefined,'','   '])('keeps the tenant ID out of the grant dialog title with missing name %s',async name=>{
  identity(['system.tenants.view'])
  api.mockImplementation(async url => {
    if (url === '/tenants') return page({id,name,status:1})
    if (url.endsWith('grantable-menus')) return tree
    if (url.endsWith('feature-grants')) return {version:1,grantedMenuIds:[]}
    return page()
  })
  const view=mount(DirectoryPage,{global,props:{resource:'tenants'}})
  await flushPromises()
  await clickAction(view,t('platform.featureGrants.title'))
  const grants=view.getComponent(FeatureGrants)
  expect(grants.props()).toMatchObject({id,name:'—'})
  expect(grants.get('.modal').attributes('title')).toBe(t('platform.featureGrants.title')+' · —')
  expect(grants.text()).not.toContain(id)
  expect(api.mock.calls.some(([path])=>path==='/tenants/'+id+'/feature-grants')).toBe(true)
  view.unmount()
})
it.each([true,false])('opens tenant grants in place and respects write permission (%s)',async manage=>{
  identity(['system.tenants.view',...(manage ? ['system.tenants.manage'] : [])])
  api.mockImplementation(async url => {
    if (url === '/tenants') return page({id,name:'Customer',status:1})
    if (url.endsWith('grantable-menus')) return tree
    if (url.endsWith('feature-grants')) return {version:1,grantedMenuIds:['11']}
    return page()
  })
  const view=mount(DirectoryPage,{global,props:{resource:'tenants'}})
  await flushPromises()
  expect(view.findComponent(FeatureGrants).exists()).toBe(false)
  await clickAction(view,t('platform.featureGrants.title'))
  const grants=view.findComponent(FeatureGrants)
  expect(grants.props()).toMatchObject({id,name:'Customer'})
  expect(grants.findComponent(AdaptiveSelect).exists()).toBe(manage)
  expect(grants.get<HTMLInputElement>('[data-menu-id="11"] input').element.disabled).toBe(!manage)
  if (manage) {
    await grants.get('[data-menu-id="11"] input').setValue(false)
    vi.mocked(dialogs.confirmAction).mockRejectedValueOnce('cancel')
    await click(grants,'common.close')
    expect(view.findComponent(FeatureGrants).exists()).toBe(true)
  }
  await click(grants,'common.close')
  expect(view.findComponent(FeatureGrants).exists()).toBe(false)
  expect(api.mock.calls.some(([,opts])=>opts?.method==='PUT')).toBe(false)
})

it('blocks a stale server preview before confirmation or saving', async () => {
  const path = '/tenants/'+id+'/feature-grants'
  api.mockImplementation(async url => {
    if (url.endsWith('/history')) return page()
    if (url.endsWith('grantable-menus')) return tree
    if (url === '/tenant-packages') return page({id:'4',menuIds:['11'],status:1})
    if (url.endsWith('/preview')) return {version:9,removedMenuIds:['12']}
    return {tenantId:id,version:8,grantedMenuIds:['12']}
  })
  const view = mount(FeatureGrants,{global,props:{id,name:'Customer'}})
  await flushPromises()
  view.getComponent(AdaptiveSelect).vm.$emit('change','4')
  await flushPromises()
  await click(view,'common.save')
  expect(view.text()).toContain(t('wave.stale'))
  expect(dialogs.confirmAction).not.toHaveBeenCalled()
  expect(api.mock.calls.some(([,o])=>o?.method==='PUT')).toBe(false)
})

it('confirms before resetting a tenant administrator and displays the returned account once',async ()=>{
  api.mockImplementation(async url => url.endsWith('/reset-admin-password') ? {account:'dedicated',temporaryPassword:'one-time-sample'} :
    page({id,code:'tenant',name:'Customer',version:4,status:1}))
  const view=mount(DirectoryPage,{global,props:{resource:'tenants'}})
  await flushPromises()
  vi.mocked(dialogs.confirmAction).mockRejectedValueOnce('cancel')
  await clickAction(view,t('wave.resetAdmin'))
  expect(api.mock.calls.some(([,o])=>o?.method==='POST')).toBe(false)
  await clickAction(view,t('wave.resetAdmin'))
  expect(api).toHaveBeenCalledWith('/tenants/'+id+'/reset-admin-password',{method:'POST'})
  expect(view.text()).toContain('dedicated')
  expect(view.text()).toContain('one-time-sample')
})

it('syncs the selected package version with both management permissions',async()=>{
  api.mockImplementation(async url=>url.endsWith('/sync')?{updatedCount:1}:page({id,name:'Demo',status:1,version:6}))
  const view=mount(DirectoryPage,{global,props:{resource:'tenant-packages'}})
  await flushPromises()
  await clickAction(view,t('wave.sync'))
  expect(api).toHaveBeenCalledWith('/tenant-packages/'+id+'/sync',{method:'POST',body:{version:6}})
})
it.each([true,false])('keeps an empty organization filter for all accounts (platform=%s)',async platform=>{
  identity(['user.view'],platform)
  api.mockImplementation(async url=>url==='/users'?page({id}):[])
  const view=mount(DirectoryPage,{global,props:{resource:'users'}})
  await flushPromises()
  expect(view.find('.facet-layout').exists()).toBe(true)
  expect(view.text()).toContain(t('facet.allDepartments'))
  view.unmount()
})
it('uses the employee transfer endpoint for eligible user IDs only',async()=>{
  identity(['user.view','user.manage'],false)
  const row={id,realName:'Person',accountType:777}
  api.mockImplementation(async url=>url==='/orgs/tree'?[{id:'15',name:'Sales'}]:url==='/users'?page(row):[])
  const view=mount(DirectoryPage,{global,props:{resource:'users'}})
  await flushPromises()
  view.getComponent(AdaptiveTable).vm.$emit('selection-change',[row,{id:'1',accountType:777},{id:'2',accountType:888}])
  await flushPromises()
  await click(view,'wave.transfer')
  view.findAllComponents(AdaptiveSelect).at(-1)!.vm.$emit('update:modelValue','15')
  await flushPromises()
  await click(view,'form.confirm')
  expect(api).toHaveBeenCalledWith('/users/transfer',{method:'POST',body:{targetOrgId:'15',userIds:[id]}})
})

const orgTree = [{id:'1',name:'Group',orgType:'101',children:[
  {id:'2',name:'Company',orgType:'201',children:[{id:'3',name:'Team',orgType:'501'}]},
  {id:'4',name:'Subgroup',orgType:'101',parentId:'1'},
]}]
it('keeps the full ancestor chain when filtering organization types',async()=>{
  identity(['dept.view'],false)
  api.mockResolvedValue(orgTree)
  const view=mount(DirectoryPage,{global,props:{resource:'orgs'}})
  await flushPromises()
  const picker=view.findAllComponents(SysDict).find(c=>c.props('code')==='org_type')!
  picker.vm.$emit('update:modelValue','501')
  picker.vm.$emit('change','501')
  await flushPromises()
  const titles=()=>view.findAllComponents(TreeTitle).map(node=>node.props('title'))
  expect(titles()).toEqual(['Group','Company','Team'])
  await click(view,'common.reset')
  await click(view,'facet.expand')
  expect(titles()).toEqual(['Group','Company','Team','Subgroup'])
})
it.each(['new','4','1'])('enforces group parent and child constraints in organization editor %s',async key=>{
  identity(['dept.manage'],false)
  const codes=['101','201','301','401','501']
  useSessionStore().dicts={org_type:codes.map(value=>({value,label:value,isDefault:value==='101'}))}
  const target=key==='new'?undefined:key==='1'?orgTree[0]:orgTree[0].children[1]
  api.mockImplementation(async url=>url==='/orgs/tree'?orgTree:url==='/users/options'?[]:target)
  const view=mount(RecordEditor,{global,props:{resource:'orgs',target}})
  await flushPromises()
  const picker=view.findAllComponents(SysDict).find(c=>c.props('code')==='org_type')!
  const values=()=>picker.props('options')?.map(o=>o.value)
  if(key==='1'){
    expect(values()).toEqual(['101'])
    return
  }
  const parent=view.findAllComponents(AdaptiveSelect)[0]
  expect(values()).toEqual(codes)
  parent.vm.$emit('update:modelValue','2')
  await flushPromises()
  expect(values()).toEqual(codes.slice(1))
  expect(picker.props('modelValue')).toBeUndefined()
  expect(view.text()).toContain(t('editor.reselectOrgType'))
  for(const id of ['1','0',undefined]){
    parent.vm.$emit('update:modelValue',id)
    await flushPromises()
    expect(values()).toEqual(codes)
  }
})
it('limits department merge destinations and submits the original version',async()=>{
  identity(['dept.manage'],false)
  const root={id:'100',name:'Root',status:1}
  const source={id:'101',name:'Source',parentId:'100',status:1,version:8,children:[{id:'102',parentId:'101',name:'Child'}]}
  api.mockResolvedValue([{...root,children:[source,{id:'104',parentId:'100',status:2,name:'Disabled'}]}])
  const view=mount(DirectoryPage,{global,props:{resource:'orgs'}})
  await flushPromises()
  await click(view,'facet.expand')
  await clickAction(view,t('wave.merge'),1)
  const target = view.findAllComponents(AdaptiveSelect).at(-1)!
  target.vm.$emit('update:modelValue','102')
  await flushPromises()
  await click(view,'form.confirm')
  expect(api.mock.calls.some(([url])=>url.endsWith('/merge'))).toBe(false)
  target.vm.$emit('update:modelValue','100')
  await flushPromises()
  await click(view,'form.confirm')
  expect(api).toHaveBeenCalledWith('/orgs/101/merge',{method:'POST',body:{targetOrgId:'100',version:8}})
})

it.each([undefined,'31'])('clears only the selected profile avatar with confirmation for %s',async userId=>{
  api.mockResolvedValue(true)
  const view=mount(ProfileAvatar,{global,props:{userId,name:'Alex',url:'/avatar',disabled:false}})
  await click(view,'profile.clear')
  expect(api).toHaveBeenCalledWith(userId?'/users/31/avatar':'/account/avatar',{method:'DELETE'})
  expect(view.emitted('saved')).toEqual([['']])
})

it.each([false,true])('loads site branding and restricts upload and versioned saves to managers (%s)',async write=>{
  identity([write?'settings.manage':'settings.view'],false)
  const brand={title:'Original',version:7}
  api.mockImplementation(async (url,opts)=>url.endsWith('/logo')?{logo:'/logo.png'}:opts?.method?{...opts.body,version:8}:brand)
  const view=mount(SiteSettings,{global})
  await flushPromises()
  const input=view.get<HTMLInputElement>('label input')
  expect(input.element.readOnly).toBe(!write)
  expect(view.find('input[type=file]').exists()).toBe(write)
  if(!write) return
  await input.setValue('New title')
  const file=view.get('input[type=file]')
  Object.defineProperty(file.element,'files',{value:[new File(['img'],'test.png',{type:'image/png'})]})
  await file.trigger('change')
  await flushPromises()
  expect(api.mock.calls[1][1]?.body.get('file').name).toBe('test.png')
  expect(view.get('img').attributes('src')).toBe('/logo.png')
  await click(view,'common.save')
  expect(api).toHaveBeenCalledWith('/site-settings',{method:'PUT',body:{title:'New title',logo:'/logo.png',version:7}})
  expect(useSessionStore().siteTitle).toBe('New title')
  expect(useSessionStore().brand).toEqual({title:'New title',logoUrl:'/logo.png'})
})
it('previews the uploaded background and persists the new path or null on save',async()=>{
  identity(['settings.manage'],false)
  const session=useSessionStore()
  session.branding={...session.tenant!,matched:true}
  const path='/api/v1/site-settings/login-background/2-3'
  api.mockImplementation(async (url,opts)=>url.endsWith('/login-background')?{loginBackground:path}:opts?.method?{...opts.body,version:2}:{version:1})
  const view=mount(SiteSettings,{global:{stubs:{TWatermark:true}}})
  await flushPromises()
  const input=view.get('#loginBackground')
  expect(view.get('.page-heading .heading-actions').text()).toContain(t('common.save'))
  const removeButtons = () => view.findAll('button').filter(b => actionName(b) === t('common.remove'))
  expect(removeButtons().length).toBeGreaterThan(0)
  expect(removeButtons().every(b=>b.element.disabled)).toBe(true)
  Object.defineProperty(input.element,'files',{value:[new File([new Uint8Array(5*1024**2)],'art.webp',{type:'image/webp'})]})
  await input.trigger('change')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/site-settings/login-background',{method:'POST',body:expect.any(FormData)})
  expect(view.get('.sample .background').attributes('src')).toBe(path)
  expect(session.branding.loginBackground).toBeUndefined()
  await click(view,'common.save')
  expect(session.branding.loginBackground).toBe(path)
  expect(session.tenant?.loginBackground).toBe(path)
  const active = removeButtons().filter(b=>!b.element.disabled)
  expect(active).toHaveLength(1)
  await active[0].trigger('click')
  await flushPromises()
  expect(removeButtons().every(b=>b.element.disabled)).toBe(true)
  expect(view.find('.sample .background').exists()).toBe(false)
  await click(view,'common.save')
  expect(api).toHaveBeenLastCalledWith('/site-settings',{method:'PUT',body:{loginBackground:null,version:2}})
  expect(session.branding.loginBackground).toBeNull()
})
it('previews the draft watermark in TDesign and updates the tenant only after saving',async()=>{
  identity(['settings.manage'],false)
  const session = useSessionStore()
  session.current = {...session.current!,realName:'Alex',account:'alex01',watermarkConfig:{enabled:true,gapX:120,gapY:90,opacity:10,fontSize:14}}
  const original = {...appearance}
  api.mockImplementation(async (_,opts)=>opts?.method ? {...opts.body,version:2} : {version:1})
  const view = mount(SiteSettings,{global:{stubs:{TWatermark:true}}})
  await flushPromises()
  const input = view.findAll('label input')[2]
  const preview = () => view.findComponent({name:'TWatermark'})
  try {
    expect(preview().props('watermarkContent').map((item:{text:string})=>item.text)).toEqual(['alex01-Alex'])
    await input.setValue('  Company internal  ')
    expect(preview().props('watermarkContent').map((item:{text:string})=>item.text)).toEqual(['Company internal','alex01-Alex'])
    expect(session.tenant?.watermark).toBeUndefined()
    const font = preview().props('watermarkContent')[0]
    changeAppearance({...original,mode:original.mode==='dark'?'light':'dark'})
    await flushPromises()
    expect(preview().props('watermarkContent')[0].fontColor).not.toBe(font.fontColor)
    await click(view,'common.save')
    expect(session.tenant?.watermark?.trim()).toBe('Company internal')
    await input.setValue('')
    expect(preview().props('watermarkContent').map((item:{text:string})=>item.text)).toEqual(['alex01-Alex'])
    expect(session.tenant?.watermark?.trim()).toBe('Company internal')
    await click(view,'common.save')
    expect(session.tenant?.watermark).toBe('')
    expect(preview().props('watermarkContent').map((item:{text:string})=>item.text)).toEqual(['alex01-Alex'])
    session.current = {...session.current!,realName:'alex01'}
    await flushPromises()
    expect(preview().props('watermarkContent').map((item:{text:string})=>item.text)).toEqual(['alex01-alex01'])
  } finally { changeAppearance(original) }
})
it('selects a leader by employee id and submits the org version',async()=>{
  identity(['dept.manage'],false)
  const row={id:'2',name:'Company',code:'A',orgType:'201',version:3,status:1,parentId:'1',sortNo:0}
  api.mockImplementation(async url=>url==='/orgs/tree'?orgTree:url==='/users/options'?[{id,name:'Alex',account:'a'}]:row)
  const view=mount(RecordEditor,{global,props:{resource:'orgs',target:row}})
  await flushPromises()
  const leader=view.findAllComponents(AdaptiveSelect).find(c=>c.attributes('aria-label')===t('wave.leader') || c.props('ariaLabel')===t('wave.leader'))!
  leader.vm.$emit('update:modelValue',id)
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/orgs/2',{method:'PUT',body:expect.objectContaining({leaderUserId:id,version:3})})
})
it('excludes the primary organization and submits explicit clearing after avatar update',async()=>{
  identity(['user.manage','user.view'],false)
  const row={id,realName:'User',account:'alex',accountType:777,orgId:'1',extraOrgIds:['2'],posId:'8',version:4,status:1,employeeStatus:'ACTIVE',employmentType:'FULL',gender:0,sortNo:0}
  api.mockImplementation(async url=>url==='/orgs/tree'?orgTree:url.endsWith('/options')||url==='/languages/active'?[]:{...row})
  const view=mount(RecordEditor,{global,props:{resource:'users',target:row}})
  await flushPromises()
  const select=(key:string)=>view.findAllComponents(AdaptiveSelect).find(c=>c.props('ariaLabel')===t(key)||c.attributes('aria-label')===t(key))!
  select('accounts.department').vm.$emit('update:modelValue','2')
  await flushPromises()
  expect(select('space.extraOrgIds').props('modelValue')).toEqual([])
  row.version++
  view.getComponent(ProfileAvatar).vm.$emit('saved','/api/v1/account/avatar/22')
  await flushPromises()
  expect(view.emitted('avatarChanged')).toHaveLength(1)
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/users/'+id,{method:'PUT',body:expect.objectContaining({orgId:'2',extraOrgIds:[],version:5})})
})
it('treats grants as a set but tracks package and notes separately', async () => {
  api.mockImplementation(async url => {
    if (url.endsWith('grantable-menus')) return ['11','12'].map(id=>({id,title:id,menuType:'ROUTE'}))
    if (url === '/tenant-packages') return page({id:'4',menuIds:['12','11'],status:1})
    if (url.endsWith('feature-grants')) return {version:3,grantedMenuIds:['11','12','11']}
    return page()
  })
  const view = mount(FeatureGrants,{global,props:{id,name:'Customer'}})
  await flushPromises()
  const saveDisabled = () => button(view,'common.save').attributes('disabled') !== undefined
  const first = view.get('[data-menu-id="11"] input')
  await first.setValue(false)
  expect(saveDisabled()).toBe(false)
  await first.setValue(true)
  expect(saveDisabled()).toBe(true)
  const pack = view.getComponent(AdaptiveSelect)
  pack.vm.$emit('change','4')
  await flushPromises()
  expect(saveDisabled()).toBe(false)
  pack.vm.$emit('change',undefined)
  await flushPromises()
  expect(saveDisabled()).toBe(true)
  const note = view.get('.grants label .t-input__inner')
  await note.setValue('Changed')
  expect(saveDisabled()).toBe(false)
  await note.setValue('')
  await click(view,'common.close')
  expect(view.emitted('close')).toHaveLength(1)
  expect(dialogs.confirmAction).not.toHaveBeenCalled()
})

it('reports brand image availability without showing stored paths to viewers', async () => {
  identity(['settings.view'])
  api.mockResolvedValue({title:'Example', logo:'/private/company-logo.png', loginBackground:'', version:8})
  const view = mount(SiteSettings,{global})
  await flushPromises()
  expect(view.get('.brand-fields.form-grid').text()).toContain(t('parameters.configured'))
  expect(view.get('.brand-fields').text()).toContain(t('parameters.unconfigured'))
  expect(view.text()).not.toContain('/private/company-logo.png')
  expect(view.find('.brand-fields input[type=file]').exists()).toBe(false)
})
