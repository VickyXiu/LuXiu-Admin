import { openPopup } from './controlQueries'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { defineComponent, nextTick } from 'vue'
import { Button as TButton, Form as TForm, InputNumber as TInputNumber, MessagePlugin, Select as TSelect } from 'tdesign-vue-next'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { t } from '../src/modules/configuration/composables/messageStore'
import { resetQueries } from '../src/utils/queryClient'
import { request } from '../src/utils/apiClient'
import DictOptionDialog from '../src/components/DictOptionDialog.vue'
import SysDict from '../src/components/SysDict.vue'
import BinaryChoice from '../src/components/BinaryChoice.vue'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request:vi.fn(),
  readPaginationConfiguration:()=>({defaultSize:10,maxSize:100,sizes:[10,20,50,100]}),
}))
const api=vi.mocked(request)
const code='oa_process_category'
const type={code,id:'885239092219973',name:'Approval categories',isTenant:'Y',status:1}
const global={stubs:{PageDialog:{template:'<section role="dialog"><slot/><slot name="footer"/></section>'}}}
const opts={mode:'select' as const,code}
const catalog=(row=type)=>({items:[{...row,code:'other_'+code,id:'100'},row],total:2})
const initial={value:'0',label:'One',status:1}
const statuses=[{value:'1',label:'On',isEnum:true},{value:'2',label:'Off',isEnum:true}]
const yesNo=[{value:'1',label:'Yes'},{value:'2',label:'No'}]
const host=defineComponent({components:{SysDict,TForm},template:'<t-form disabled><SysDict mode="select" code="oa_process_category" /></t-form>'})

enableAutoUnmount(afterEach)
beforeEach(()=>{
  resetQueries()
  setActivePinia(createPinia())
  const session=useSessionStore()
  session.current={userId:'82',tenantId:'19',isSuperAdmin:false,tenant:{id:'19'},permissions:['dict.manage']} as Identity
  session.dicts={common_status:statuses,yes_no:yesNo,[code]:[initial]}
  api.mockReset()
  vi.spyOn(MessagePlugin,'success').mockImplementation(async ()=>({close:vi.fn()}))
  vi.spyOn(MessagePlugin,'warning').mockImplementation(async ()=>({close:vi.fn()}))
})
afterEach(()=>vi.restoreAllMocks())

async function show(view:ReturnType<typeof mount>){
  const select = view.getComponent(TSelect)
  if (select.props('disabled')) await select.get('input').trigger('click')
  else await openPopup(select.get('input'), () => !!select.props('popupVisible'))
  await flushPromises()
}

it('does not load or show maintenance in custom, enum, disabled, system-only and unauthorized selects',async()=>{
  const session=useSessionStore()
  for (const extra of [{options:[]},{disabled:true},{code:'common_status'}]) {
    const view=mount(SysDict,{props:{...opts,...extra}})
    await show(view)
    expect(view.findAllComponents(TButton).some(item=>item.text()===t('dictionary.addOption'))).toBe(false)
  }
  const inherited=mount(host)
  await show(inherited)
  expect(inherited.findAllComponents(TButton).some(item=>item.text()===t('dictionary.addOption'))).toBe(false)
  const restricted=mount(SysDict,{props:opts})
  for (const item of [{...initial,source:'ENUM' as const},{...initial,isTenant:'N'}]){
    session.dicts={[code]:[item]}
    await nextTick()
    await show(restricted)
    expect(restricted.findAllComponents(TButton).some(item=>item.text()===t('dictionary.addOption'))).toBe(false)
  }
  session.current={...session.current!,permissions:['dict.view']}
  session.dicts={[code]:[]}
  await nextTick()
  await show(restricted)
  expect(restricted.findAllComponents(TButton).some(item=>item.text()===t('dictionary.addOption'))).toBe(false)
  expect(api).not.toHaveBeenCalled()
})
it.each([{isEnum:true},{isTenant:'N'},{status:2},{code:'unrelated'}])('checks authoritative metadata for empty dictionaries (%o)',async change=>{
  useSessionStore().dicts={[code]:[]}
  api.mockResolvedValue(catalog({...type,...change}))
  const view=mount(SysDict,{props:opts})
  await show(view)
  expect(view.findAllComponents(TButton).some(item=>item.text()===t('dictionary.addOption'))).toBe(false)
})
it('offers both actions when the list is empty and links to the exact type in an isolated tab',async()=>{
  useSessionStore().dicts={[code]:[]}
  api.mockResolvedValue(catalog())
  const view=mount(SysDict,{global,props:opts})
  expect(api).not.toHaveBeenCalled()
  await show(view)
  expect(api).toHaveBeenCalledWith('/dict-types',expect.objectContaining({query:{keyword:code,page:1,pageSize:100,status:1}}))
  const link=view.findAllComponents(TButton).find(item=>item.text()===t('dictionary.manageAll'))!
  expect(link.attributes()).toMatchObject({href:'/dicts?dictTypeId='+type.id,target:'_blank',rel:'noopener noreferrer'})
  expect(link.text()).toBe(t('dictionary.manageAll'))
  await view.findAllComponents(TButton).find(item=>item.text()===t('dictionary.addOption'))!.trigger('click')
  await vi.waitFor(()=>expect(view.findComponent(DictOptionDialog).exists()).toBe(true))
  expect(view.text()).toContain(type.name)
  expect(view.text()).not.toContain(code)
  await view.setProps({disabled:true})
  expect(view.findAllComponents(TButton).some(item=>item.text()===t('dictionary.addOption'))).toBe(false)
  expect(view.findComponent(DictOptionDialog).exists()).toBe(false)
})

it.each([false,true])('validates required values, persists the correct owner and fills the original selection (multiple %s)',async multiple=>{
  const session=useSessionStore()
  const isSystem=!multiple
  session.current={...session.current!,tenantId:isSystem?'0':'19',isSuperAdmin:isSystem,tenant:{...session.tenant!,id:isSystem?'0':'19'}}
  const result={id:'202',label:'Travel',value:multiple?'7':'TRAVEL',status:1}
  api.mockImplementation(async path=>path==='/dict-types'?catalog():path==='/dicts/all'?{...session.dicts,[code]:[initial,result]}:result)
  const view=mount(SysDict,{global,props:{...opts,multiple,numeric:multiple,modelValue:multiple?[0]:'0'}})
  await show(view)
  await view.findAllComponents(TButton).find(item=>item.text()===t('dictionary.addOption'))!.trigger('click')
  await vi.waitFor(()=>expect(view.findComponent(DictOptionDialog).exists()).toBe(true))
  const modal=view.getComponent(DictOptionDialog)
  const submit=()=>modal.findAllComponents(TButton).find(b=>b.text()===t('common.save'))!.trigger('click')
  await submit()
  await flushPromises()
  expect(api).toHaveBeenCalledTimes(1)
  expect(modal.getComponent(TInputNumber).props('modelValue')).toBeUndefined()
  expect(modal.getComponent(BinaryChoice).props('modelValue')).toBeUndefined()
  expect(modal.getComponent(SysDict).props('modelValue')).toBeUndefined()
  const input=(key:string)=>modal.get('input[aria-label="'+t(key)+'"]')
  expect(input('space.ownerScope').attributes('readonly')).toBeDefined()
  expect((input('space.ownerScope').element as HTMLInputElement).value).toBe(t(isSystem?'space.SYSTEM':'space.TENANT'))
  await input('space.label').setValue(' Travel ')
  await input('dictionary.stored').setValue(multiple?'invalid':result.value)
  modal.getComponent(TInputNumber).vm.$emit('update:modelValue',0)
  modal.getComponent(BinaryChoice).vm.$emit('update:modelValue',false)
  modal.getComponent(SysDict).vm.$emit('update:modelValue',1)
  await nextTick()
  if(multiple){
    await submit()
    expect(api).toHaveBeenCalledTimes(1)
    await input('dictionary.stored').setValue('7')
  }
  await submit()
  await flushPromises()
  expect(api.mock.calls.map(([path])=>path)).toEqual(['/dict-types','/dict-items','/dicts/all'])
  expect(api.mock.calls[1][1]).toEqual({method:'POST',body:{
    dictTypeId:type.id,ownerScope:isSystem?'SYSTEM':'TENANT',label:'Travel',value:result.value,orderNo:0,isDefault:false,status:1,
  }})
  expect(session.dicts[code]).toContainEqual(result)
  expect(view.emitted('change')).toEqual([[multiple?[0,7]:'TRAVEL']])
  expect(view.emitted('update:modelValue')).toEqual(view.emitted('change'))
  expect(view.findComponent(DictOptionDialog).exists()).toBe(false)
  expect(MessagePlugin.success).toHaveBeenCalledOnce()
})
it('applies explicit dictionary defaults and retries failed reloads without a second POST',async()=>{
  const session=useSessionStore()
  session.dicts={common_status:[{...statuses[0],isDefault:true}],yes_no:[{...yesNo[1],isDefault:true}]}
  api.mockResolvedValueOnce({value:'ITEM'}).mockRejectedValueOnce(new Error('refresh')).mockResolvedValueOnce({})
  const view=mount(DictOptionDialog,{global,props:{dictionary:type,numeric:false}})
  await view.get('input[aria-label="'+t('space.label')+'"]').setValue('Item')
  await view.get('input[aria-label="'+t('dictionary.stored')+'"]').setValue('ITEM')
  view.getComponent(TInputNumber).vm.$emit('update:modelValue',1)
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(api.mock.calls[0][1]?.body).toMatchObject({isDefault:false,status:1})
  expect(view.text()).toContain(t('dictionary.refreshFailed'))
  expect(view.emitted('saved')).toBeUndefined()
  await view.findAllComponents(TButton).find(b=>b.text()===t('common.retry'))!.trigger('click')
  await flushPromises()
  expect(api.mock.calls.map(([url])=>url)).toEqual(['/dict-items','/dicts/all','/dicts/all'])
  expect(view.emitted('saved')).toEqual([['ITEM']])
})
