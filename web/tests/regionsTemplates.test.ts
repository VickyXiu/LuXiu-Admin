import { openPopup } from './controlQueries'
import { Cascader as TCascader } from 'tdesign-vue-next'
import { selectOptions } from './controlQueries'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import * as dialogs from '../src/components/confirmAction'
import { checkSwitchField } from './switchField'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { createPinia, getActivePinia, setActivePinia } from 'pinia'
import { MessagePlugin } from 'tdesign-vue-next'
import { ApiError, request, type Row } from '../src/utils/apiClient'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { t } from '../src/modules/configuration/composables/messageStore'
import { defaultTexts } from '../src/modules/configuration/model/localeTexts'
import { englishFallbacks } from '../src/modules/configuration/model/englishFallbacks'
import RegionsPage from '../src/modules/configuration/pages/RegionsPage.vue'
import ListPagination from '../src/components/ListPagination.vue'
import RegionCascader from '../src/components/RegionCascader.vue'
import NotificationRulesPage from '../src/modules/collaboration/pages/NotificationRulesPage.vue'
import { clickAction } from './rowActions'

vi.mock('../src/utils/apiClient',async original=>({
  ...await original<typeof import('../src/utils/apiClient')>(),request:vi.fn(),
  readPaginationConfiguration:()=>({defaultSize:20,maxSize:100,sizes:[20,50,100]}),
}))
const api=vi.mocked(request as (url:string,options?:Row)=>Promise<unknown>)
const global={get plugins() { return [getActivePinia()!] }, stubs:{PageDialog:{template:'<div class="modal"><slot/><slot name="footer"/></div>'}}}
const root={id:'9007199254740993',parentId:'0',level:1,name:'Guangdong',code:'44',status:1,hasChildren:true,version:3}
const child={...root,id:'2',parentId:root.id,level:2,name:'Guangzhou',code:'4401',hasChildren:false}
enableAutoUnmount(afterEach)
beforeEach(()=>{
  setActivePinia(createPinia())
  useSessionStore().dicts = {
    region_level: [1,2,3,4].map(value => ({ value, label:t('regions.' + value) })),
    region_sync_level:[{value:'4', label:t('regions.four')},{value:'3', label:t('regions.three')}],
    region_sync_scope:[{value:'false',label:t('regions.nationwide')},{value:'true',label:t('regions.specific')}],
  }
  api.mockReset()
  vi.stubGlobal('matchMedia',()=>({matches:false,addEventListener(){},removeEventListener(){}}))
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  useSessionStore().current={userId:'1',tenantId:'1',isSuperAdmin:false,tenant:{id:'1'},permissions:['settings.manage']} as Identity
})
afterEach(()=>{vi.useRealTimers();vi.unstubAllGlobals();vi.restoreAllMocks();MessagePlugin.closeAll()})
it('resolves an existing region path exactly once, lazy loads enabled children and clears',async()=>{
  api.mockImplementation(async (url,o)=>url==='/regions/2'?{...child,ancestors:[root,child]}:o?.query.parentId==='0'?[root]:[child])
  const view=mount(RegionCascader,{props:{modelValue:'2',checkStrictly:true}})
  await flushPromises()
  const control=view.getComponent(TCascader)
  expect(control.props('modelValue')).toEqual([root.id,'2'])
  expect(api).toHaveBeenCalledWith('/regions',{query:{parentId:'0',enabledOnly:true}})
  expect(api).toHaveBeenCalledWith('/regions',{query:{parentId:root.id,enabledOnly:true}})
  expect(view.get<HTMLInputElement>('input').element.value).toContain('Guangzhou')
  control.vm.$emit('change',[root.id],{source:'check'})
  expect(view.emitted('update:modelValue')?.[0]).toEqual([root.id])
  control.vm.$emit('change',[],{source:'clear'})
  expect(view.emitted('update:modelValue')?.[1]).toEqual([undefined])
})
const syncPath='/regions/sync-amap'
const statusPath=syncPath+'/status'
const running={status:'RUNNING',maxLevel:4,progressPercent:25,completedBatches:2,totalBatches:8,createdCount:10}
it('shows a localized empty cascader without offering unsynced provinces or modifying the selection',async()=>{
  api.mockResolvedValue([])
  const view=mount(RegionCascader,{attachTo:document.body})
  await flushPromises()
  await openPopup(view.get('input'), () => !!document.querySelector('.t-cascader__panel'))
  await flushPromises()
  expect(api).toHaveBeenCalledTimes(1)
  expect(api).toHaveBeenCalledWith('/regions',{query:{parentId:'0',enabledOnly:true}})
  expect(document.querySelector('.t-cascader__panel')?.textContent).toBe(t('common.noRecords'))
  expect(view.emitted('update:modelValue')).toBeUndefined()
})
it('starts a nationwide sync from the empty tree and replaces the prompt when the first province arrives',async()=>{
  let populated=false
  api.mockImplementation(async url=>{
    if(url===statusPath) return {status:'IDLE'}
    if(url===syncPath) { populated=true; return {...running,status:'SUCCEEDED',progressPercent:100} }
    return populated ? [root] : []
  })
  const view=mount(RegionsPage,{global})
  await flushPromises()
  expect(view.get('.region-empty .table-empty').text()).toBe(t('common.noRecords'))
  await view.get('.region-empty .t-button').trigger('click')
  expect(view.findAll('.sync-options .t-is-checked')).toHaveLength(0)
  expect(view.get('.modal button.t-button--theme-primary.t-button--variant-base').attributes('disabled')).toBeDefined()
  await view.findAll('.sync-options label.t-radio')[0].trigger('click')
  await view.findAll('.sync-options label.t-radio')[2].trigger('click')
  expect(view.get('.modal').text()).toContain(t('regions.nationwide'))
  expect(view.get('.modal').text()).not.toContain(t('regions.specific'))
  expect(view.find('.modal .t-select__wrap').exists()).toBe(false)
  await clickAction(view,t('regions.start'))
  expect(api).toHaveBeenCalledWith(syncPath,expect.objectContaining({body:{maxLevel:4,provinceCodes:[]}}))
  expect(api.mock.calls.filter(([url])=>url===statusPath)).toHaveLength(1)
  expect(view.find('.region-empty').exists()).toBe(false)
  expect(view.get('.region-name').text()).toBe(root.name)
})
it('keeps the empty tree read-only for viewers',async()=>{
  useSessionStore().current!.permissions=['settings.view']
  api.mockResolvedValue([])
  const view=mount(RegionsPage,{global})
  await flushPromises()
  expect(view.get('.table-empty').text()).toBe(t('common.noRecords'))
  expect(view.find('.region-sync,.region-empty').exists()).toBe(false)
  expect(api).toHaveBeenCalledTimes(1)
})
it('does not show the first sync prompt for an empty search result',async()=>{
  api.mockImplementation(async (url,o)=>url===statusPath ? {status:'IDLE'} : o?.query.parentId==='0' ? [root] : [])
  const view=mount(RegionsPage,{global})
  await flushPromises()
  expect(view.get('.region-name').text()).toBe(root.name)
  await view.get('.toolbar input').setValue('No matches')
  await view.get('form.toolbar').trigger('submit')
  await flushPromises()
  expect(view.find('.region-sync').exists()).toBe(true)
  expect(view.find('.region-empty').exists()).toBe(false)
  expect(view.get('.table-empty').text()).toBe(t('common.noRecords'))
})
it('uses the same fourth-level label for browsing and sync',()=>{
  for(const [texts,label] of [[defaultTexts,'乡镇/街道'],[englishFallbacks,'Township / Subdistrict']] as const){
    expect(texts['regions.4']).toBe(label)
    expect(texts['regions.four']).toContain(label)
  }
})
it('browses and inspects read-only regions without sync privileges or write actions',async()=>{
  useSessionStore().current!.permissions=['settings.view']
  useSessionStore().dicts.region_level=[{value:'2',label:'Municipal area'}]
  api.mockImplementation(async (url,o)=>url==='/regions/2'?{...child,ancestors:[root,child]}:o?.query.parentId==='0'?[root]:[child])
  const view=mount(RegionsPage,{global})
  await flushPromises()
  expect(api).toHaveBeenCalledTimes(1)
  expect(view.find('.region-sync,.table-action').exists()).toBe(false)
  await view.get('.region [aria-expanded]').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/regions',{query:{parentId:root.id}})
  await view.findAll('.region-name')[1].trigger('click')
  await flushPromises()
  expect(view.get('.region-details').text()).toContain('Guangdong / Guangzhou')
  expect(view.get('.region-details').text()).toContain('Municipal area')
  expect(view.get('.t-table tbody').text()).toContain('Municipal area')
  await clickAction(view,t('common.close'))
  await view.get('.toolbar input').setValue('City')
  await view.get('form.toolbar').trigger('submit')
  expect(api).toHaveBeenLastCalledWith('/regions',{query:{keyword:'City'}})
  expect(view.find('.region [aria-expanded]').exists()).toBe(false)
  await clickAction(view,t('common.reset'))
  expect(api).toHaveBeenLastCalledWith('/regions',{query:{parentId:'0'}})
})
it('paginates flat searches and keeps the loaded provinces available while filtering',async()=>{
  const items=Array.from({length:125},(_,i)=>({...child,id:String(i+1),level:4,name:'Town '+i}))
  api.mockImplementation(async (url,o)=>url===statusPath ? {status:'IDLE'} : o?.query.level ? items : [root])
  const view=mount(RegionsPage,{global})
  await flushPromises()
  view.getComponent(AdaptiveSelect).vm.$emit('update:modelValue',4)
  await view.get('form.toolbar').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/regions',{query:{level:4}})
  const pager=view.getComponent(ListPagination)
  expect(pager.props('total')).toBe(items.length)
  expect(view.findAll('.region-name')).toHaveLength(pager.props('size'))
  pager.vm.$emit('change',2)
  await flushPromises()
  expect(view.get('.region-name').text()).toBe('Town '+pager.props('size'))
  await clickAction(view,t('regions.sync'))
  await view.findAll('.sync-options label.t-radio')[3].trigger('click')
  const options=selectOptions(view.findAllComponents(AdaptiveSelect).find(item=>item.props('multiple'))!)
  expect(options.map(option=>[option.label,option.value])).toEqual([[root.name,'440000']])
})
it('starts a nationwide four-level sync, polls in the background and refreshes the tree on completion',async()=>{
  vi.useFakeTimers()
  let started=false
  api.mockImplementation(async url=>{
    if(url==='/regions') return [root]
    if(url===syncPath) { started=true; return running }
    return started ? {...running,status:'SUCCEEDED',progressPercent:100,totalCount:82} : {status:'IDLE'}
  })
  const view=mount(RegionsPage,{global})
  await flushPromises()
  await clickAction(view,t('regions.sync'))
  expect(view.get('.sync-hint').text()).toContain('region.amap_key')
  await view.findAll('.sync-options label.t-radio')[0].trigger('click')
  await view.findAll('.sync-options label.t-radio')[2].trigger('click')
  await clickAction(view,t('regions.start'))
  expect(api).toHaveBeenCalledWith(syncPath,expect.objectContaining({method:'POST',body:{maxLevel:4,provinceCodes:[]}}))
  expect(view.get('.batch').text()).toContain('2 / 8')
  await clickAction(view,t('common.close'))
  expect(view.get('.region-sync').text()).toContain('25%')
  await view.get('.region-sync').trigger('click')
  await vi.advanceTimersByTimeAsync(1500)
  expect(view.get('.sync-progress').text()).toContain(t('regions.succeeded'))
  expect(view.get('.sync-counts').text()).toContain('82')
  expect(api.mock.calls.filter(([url])=>url==='/regions')).toHaveLength(2)
  await vi.advanceTimersByTimeAsync(5000)
  expect(api.mock.calls.filter(([url])=>url===statusPath)).toHaveLength(2)
})
it('requires a province for selective sync and guides users to configure a missing key',async()=>{
  api.mockImplementation(async url=>{
    if(url===syncPath) throw new ApiError(400,{code:'REGION_AMAP_KEY_MISSING'})
    return url===statusPath ? {status:'IDLE'} : [root]
  })
  const view=mount(RegionsPage,{global})
  await flushPromises()
  await clickAction(view,t('regions.sync'))
  const radios=view.findAll('.sync-options label.t-radio')
  await radios[1].trigger('click')
  await radios[3].trigger('click')
  expect(view.get('.modal button.t-button--theme-primary.t-button--variant-base').attributes('disabled')).toBeDefined()
  view.findAllComponents(AdaptiveSelect).find(item=>item.props('multiple'))!.vm.$emit('update:modelValue',['440000'])
  await flushPromises()
  await clickAction(view,t('regions.start'))
  expect(api).toHaveBeenCalledWith(syncPath,expect.objectContaining({body:{maxLevel:3,provinceCodes:['440000']}}))
  expect(view.get('.modal').text()).toContain(t('error.REGION_AMAP_KEY_MISSING'))
  expect(view.get('.sync-hint button').text()).toBe(t('regions.configure'))
})
it('resumes a running job on entry and stops polling on unmount',async()=>{
  vi.useFakeTimers()
  api.mockImplementation(async url=>url===statusPath ? running : [root])
  const view=mount(RegionsPage,{global})
  await flushPromises()
  await view.get('.region-sync').trigger('click')
  expect(view.get('.sync-progress').text()).toContain('25%')
  expect(view.find('.sync-options').exists()).toBe(false)
  await vi.advanceTimersByTimeAsync(1500)
  view.unmount()
  await vi.advanceTimersByTimeAsync(5000)
  expect(api.mock.calls.filter(([url])=>url===statusPath)).toHaveLength(2)
})
it('recovers from a transient status error and shows the localized failure without refreshing the tree',async()=>{
  vi.useFakeTimers()
  let attempt=0
  api.mockImplementation(async url=>{
    if(url!==statusPath) return [root]
    if(++attempt===1) return running
    if(attempt===2) throw new Error('Offline')
    return {...running,status:'FAILED',errorMessage:t('error.REGION_AMAP_REJECTED')}
  })
  const view=mount(RegionsPage,{global})
  await flushPromises()
  await view.get('.region-sync').trigger('click')
  await vi.advanceTimersByTimeAsync(1500)
  expect(view.get('.modal').text()).toContain('Offline')
  await vi.advanceTimersByTimeAsync(4000)
  expect(view.get('.sync-progress').text()).toContain(t('error.REGION_AMAP_REJECTED'))
  expect(view.get('.modal').text()).not.toContain('Offline')
  expect(api.mock.calls.filter(([url])=>url==='/regions')).toHaveLength(1)
})
const key={businessType:'NOTICE_APPROVAL',channel:'EMAIL',language:'zh-CN'}
const row={...key,enabled:true,variables:[{name:'title',description:'Subject'}],titleTemplate:'Original',bodyTemplate:'Body',version:6}
async function templates(customized=true, channel='EMAIL', body='Sample'){
  api.mockImplementation(async (url,o)=>url.endsWith('/preview')?{title:'Rendered',body}:url==='/notification-rules'?[]:o?.method?true:[{...row,channel,id:'7601',customized,isOverridden:customized,canReset:customized}])
  const view=mount(NotificationRulesPage,{global})
  await flushPromises()
  await view.findAll('[role=tab]')[1].trigger('click')
  await flushPromises()
  return view
}
it('keeps notification tabs and refresh in the same header, targeting only the active tab', async()=>{
  const view=await templates()
  const header=()=>view.get('.page-heading > h1 + .page-section-tabs + .heading-actions')
  const table = view.getComponent({ name:'AdaptiveTable' })
  expect(table.props('rowKey')).toBe('templateKey')
  expect(table.props('data')[0].templateKey).toBe(JSON.stringify(key))
  expect(header().text()).toBe(t('common.refresh'))
  expect(view.get('form.toolbar > .filter-actions').text()).toContain(t('common.search'))
  expect(view.find('.toolbar .toolbar').exists()).toBe(false)
  expect(view.find('.toolbar .filter-actions.toolbar-actions').exists()).toBe(false)
  await header().get('button').trigger('click')
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[0]).toBe('/notification-templates')
  await view.findAll('[role=tab]')[0].trigger('click')
  expect(header().text()).toBe(t('common.refresh'))
  await header().get('button').trigger('click')
  await flushPromises()
  expect(api.mock.calls.at(-1)?.[0]).toBe('/notification-rules')
})
it.each(['EMAIL','INBOX'])('renders safe HTML only for email preview (%s)',async channel=>{
  const body = 'One<br>Two &amp; three<img src="x" onerror="alert(1)"><script>unsafe()</script>'
  const view = await templates(true,channel,body)
  await clickAction(view,t('common.edit'))
  await clickAction(view,t('templates.preview'))
  const article = view.get('article')
  expect(article.find('img,script').exists()).toBe(false)
  if (channel === 'EMAIL') {
    expect(article.find('br').exists()).toBe(true)
    expect(article.get('.email-preview').text()).toBe('OneTwo & three')
  } else {
    expect(article.find('br').exists()).toBe(false)
    expect(article.get('p').text()).toBe(body)
  }
})
it.each([true,false])('switches the exact notification template variant (customized=%s)',async customized=>{
  const view = await templates(customized)
  await view.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/notification-templates',{ method:'PUT',body:{
    ...key,titleTemplate:row.titleTemplate,bodyTemplate:row.bodyTemplate,enabled:false,version:6,
  }})
})
it.each([true,false])('filters, inserts, previews and versions templates (customized=%s)',async customized=>{
  useSessionStore().dicts = {notify_channel:[{value:'EMAIL',label:'Mail channel'},{value:'WECOM',label:'Robot'}]}
  const view=await templates(customized)
  const channels = selectOptions(view.findAllComponents(AdaptiveSelect)[1])
  expect(channels.map(o=>o.label)).toEqual([t('bundle.all'),'Mail channel'])
  view.findAllComponents(AdaptiveSelect)[1].vm.$emit('update:modelValue','EMAIL')
  await view.get('form.toolbar').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/notification-templates',{signal:expect.any(AbortSignal),query:expect.objectContaining({channel:'EMAIL'})})
  await clickAction(view,t('common.edit'))
  expect(view.get('.modal').text()).toContain(t('common.cancel'))
  await checkSwitchField(view.get<HTMLInputElement>('.template-fields [role="switch"]').element)
  const title=view.get<HTMLInputElement>('.modal input')
  title.element.setSelectionRange(0,0)
  await title.trigger('focus')
  await view.get('.variables button').trigger('click')
  await flushPromises()
  expect(title.element.value).toBe('{{title}}Original')
  await clickAction(view,t('templates.preview'))
  expect(view.get('article').text()).toContain('Rendered')
  expect(api).toHaveBeenLastCalledWith('/notification-templates/preview',{method:'POST',body:{...key,titleTemplate:'{{title}}Original',bodyTemplate:'Body',variables:{}}})
  await clickAction(view,t('common.save'))
  expect(api).toHaveBeenCalledWith('/notification-templates',{method:'PUT',body:expect.objectContaining({...key,version:6,titleTemplate:'{{title}}Original'})})
  expect(view.get('[aria-label="'+t('workspace.reset')+'"]').attributes('disabled') !== undefined).toBe(!customized)
})
it('restores a notification template with its stable ID and reloads the exact template list', async () => {
  const view = await templates(true)
  await clickAction(view,t('workspace.reset'))
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/notification-templates/7601/reset',{method:'POST'})
  expect(api.mock.calls.at(-1)?.[0]).toBe('/notification-templates')
})

it('restores the system regions, reloading the root and disabling a second reset', async () => {
  let tenantId = '1'
  api.mockImplementation(async url => {
    if (url === statusPath) return {status:'IDLE'}
    if (url === '/regions/reset') { tenantId = '0'; return true }
    return [{...root,tenantId}]
  })
  const view = mount(RegionsPage,{global})
  await flushPromises()
  await clickAction(view,t('workspace.reset'))
  await flushPromises()
  expect(dialogs.confirmAction).toHaveBeenCalledWith(t('regions.confirmReset'),t('workspace.reset'),t('workspace.reset'))
  expect(api.mock.calls.map(([url]) => url).filter(url => url !== statusPath)).toEqual(['/regions','/regions/reset','/regions'])
  expect(api).toHaveBeenCalledWith('/regions/reset',{method:'POST'})
  expect(view.findAll('button').find(el=>el.text()===t('workspace.reset'))?.attributes('disabled')).toBeDefined()
})

it('allows a viewer to preview but never save or restore',async()=>{
  useSessionStore().current!.permissions=['settings.view']
  const view=await templates()
  expect(view.get('[aria-label="'+t('workspace.reset')+'"]').attributes('disabled')).toBeDefined()
  await clickAction(view,t('common.view'))
  expect(view.get<HTMLTextAreaElement>('textarea').element.readOnly).toBe(true)
  expect(view.get('.modal').text()).toContain(t('common.close'))
  expect(view.get('.modal').text()).not.toContain(t('common.save'))
  await clickAction(view,t('templates.preview'))
  expect(view.get('article').text()).toContain('Sample')
})
