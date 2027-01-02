import * as dialogs from '../src/components/confirmAction'
import { beforeEach, afterEach, expect, it, vi } from 'vitest'
import { setupOaSession } from './oaSession'
import { flushPromises, mount, enableAutoUnmount } from '@vue/test-utils'
import { nextTick } from 'vue'
import { Button as TButton, DatePicker as TDatePicker, MessagePlugin } from 'tdesign-vue-next'
import { useSessionStore } from '../src/modules/tenancy/composables/sessionStore'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import { resetQueries } from '../src/utils/queryClient'
import { request, saveBlob } from '../src/utils/apiClient'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import ExportDropdown from '../src/components/ExportDropdown.vue'
import EChart from '../src/components/EChart.vue'
import OaPicker from '../src/modules/oa/components/OaPicker.vue'
import ProtocolChoice from '../src/modules/oa/components/ProtocolChoice.vue'
import Statistics from '../src/modules/oa/components/Statistics.vue'
import Intervention from '../src/modules/oa/components/Intervention.vue'
import Deliveries from '../src/modules/oa/components/Deliveries.vue'

vi.mock('../src/utils/apiClient', async importOriginal => ({
  ...await importOriginal<typeof import('../src/utils/apiClient')>(), request:vi.fn(), saveBlob:vi.fn(),
  readPaginationConfiguration:()=>({defaultSize:10,maxSize:100,sizes:[10,20,50,100]}),
  collectPaginatedItems:async (get:(p:number,size:number)=>Promise<{items:unknown[]}>)=>(await get(1,100)).items,
}))
const api=vi.mocked(request)
const global={stubs:{PageDialog:{template:'<section><slot/><slot name="footer"/></section>'},EChart:true}}
const task={id:'2',assigneeId:'10',assigneeName:'April',version:8,nodeName:'Review',nodeKey:'review',status:'PENDING',batchId:'7'}
const instance={id:'1',title:'Travel',status:'RUNNING',version:3}
const detail={instance,tasks:[task],flowGraph:{nodes:[{name:'Review',key:'review',type:'APPROVAL'}]}}
const page=(items:unknown[])=>({items,total:items.length,pageSize:10,page:1})
const button=(view:ReturnType<typeof mount>,key:string)=>view.findAllComponents(TButton).find(item=>item.text()===t(key))!
enableAutoUnmount(afterEach)
beforeEach(()=>{
  resetQueries()
  vi.clearAllMocks()
  api.mockReset()
  const session = setupOaSession()
  session.allowed=permission=>permission==='oa.monitor'
  vi.spyOn(MessagePlugin, 'success')
})
afterEach(()=>vi.restoreAllMocks())

it.each(['force-transfer','terminate','jump'])('requires a reason, a second confirmation and the instance version for %s',async op=>{
  api.mockImplementation(async key=>key.endsWith('options')?page([{id:'10',name:'April'},{id:'21',name:'Ellie'}]):{})
  const confirm=vi.spyOn(dialogs, 'confirmAction').mockRejectedValueOnce('cancel').mockResolvedValue(undefined)
  const view=mount(Intervention,{global,props:{detail,stale:false}})
  const submit=button(view,'form.confirm')
  expect(submit.props('disabled')).toBe(true)
  view.getComponent(ProtocolChoice).vm.$emit('update:modelValue',op)
  await nextTick()
  if (op==='force-transfer') {
    await flushPromises()
    expect(api).toHaveBeenCalledWith('/oa/definitions/options',expect.objectContaining({query:expect.objectContaining({kind:'APPROVER'})}))
    view.findAllComponents(AdaptiveSelect).find(item=>item.props('ariaLabel')===t('oa.task'))!.vm.$emit('update:modelValue','2')
    await nextTick()
    expect(view.getComponent(OaPicker).props('exclude')).toEqual(['10'])
    view.getComponent(OaPicker).vm.$emit('update:modelValue','21')
  }
  if (op==='jump') view.findAllComponents(AdaptiveSelect).at(-1)!.vm.$emit('update:modelValue','review')
  await view.get('textarea').setValue('    ')
  expect(submit.props('disabled')).toBe(true)
  await view.get('textarea').setValue(' Control review ')
  await view.setProps({stale:true})
  expect(submit.props('disabled')).toBe(true)
  await view.setProps({stale:false})
  await submit.trigger('click')
  await flushPromises()
  expect(confirm).toHaveBeenCalledOnce()
  expect(api.mock.calls.filter(([,args])=>args?.method==='POST')).toHaveLength(0)
  await submit.trigger('click')
  await flushPromises()
  const specific=op==='force-transfer'?{targetUserId:'21',taskId:'2'}:op==='jump'?{targetNodeKey:'review'}:{}
  expect(api).toHaveBeenCalledWith('/oa/instances/1/'+op,{method:'POST',body:{version:3,reason:'Control review',...specific}})
  expect(view.emitted('changed')).toHaveLength(1)
})
it('does not intervene after completion and does not widen a missing monitor permission',async()=>{
  const view=mount(Intervention,{global,props:{detail:{...detail,instance:{...instance,status:'APPROVED'}},stale:false}})
  view.getComponent(ProtocolChoice).vm.$emit('update:modelValue','terminate')
  await view.get('textarea').setValue('x')
  expect(button(view,'form.confirm').props('disabled')).toBe(true)
  useSessionStore().allowed=()=>false
  await view.setProps({detail})
  expect(button(view,'form.confirm').props('disabled')).toBe(true)
  expect(api).not.toHaveBeenCalled()
})
it('scopes delivery attempts to the selected request and filters the server page by status',async()=>{
  useSessionStore().dicts.oa_hook_event=[{value:'TIMEOUT',label:'Custom timeout label'}]
  api.mockResolvedValue(page([{id:'12',status:'DELIVERED',eventType:'TIMEOUT',attempts:1,history:[{result:'200'}]}]))
  const view=mount(Deliveries,{props:{instanceId:'2',definitionId:'7'},global})
  await flushPromises()
  expect(view.text()).toContain('Custom timeout label')
  expect(view.text()).toContain(t('oa.delivery.DELIVERED'))
  expect(view.text()).toContain(t('openapi.httpStatus')+' 200')
  const filter=view.getComponent(AdaptiveSelect)
  filter.vm.$emit('update:modelValue','PENDING')
  filter.vm.$emit('change','PENDING')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/oa/definitions/7/deliveries',expect.objectContaining({
    query:expect.objectContaining({instanceId:'2',state:'PENDING',page:1}),
  }))
})
it.each([
  {locale:'zh-CN',labels:['网络传输失败','回调配置无效','回调请求超时','HTTP 状态 503']},
  {locale:'en-US',labels:['Network transport failed','Invalid callback configuration','Callback request timed out','HTTP status 503']},
])('localizes callback history and last results in $locale, preserving HTTP status codes',async({locale,labels})=>{
  const results=['TRANSPORT','CONFIG','TIMEOUT','503']
  const delivery={status:'FAILED',eventType:'START',attempts:1}
  api.mockResolvedValue(page([
    {...delivery,id:'1',history:results.map((result,i)=>({at:'2026-12-25T10:00:0'+i+'Z',result}))},
    ...results.map((lastResult,i)=>({...delivery,id:String(i+2),history:[],lastResult})),
    {...delivery,id:'6',lastResult:null},
  ]))
  const original=localeState.code
  try {
    localeState.code=locale
    const view=mount(Deliveries,{props:{definitionId:'7'},global})
    await flushPromises()
    const cells=view.findAll('tbody tr').map(row=>row.get('td:last-child').text())
    expect(cells.slice(1)).toEqual([...labels,'—'])
    for (const label of labels) expect(cells[0]).toContain(label)
    expect(cells.join(' ')).not.toMatch(/TRANSPORT|CONFIG|TIMEOUT/)
  } finally { localeState.code=original }
})
it('charts outcomes and timeouts and exports exactly the selected historical process and half-open time range',async()=>{
  const blob=new Blob(['file'])
  api.mockImplementation(async path=>path.endsWith('/options')?page([{id:'6',name:'Historical'}]):path.endsWith('export')?blob:
    {started:19,approved:8,rejected:2,approvalRate:80,averageHours:0,timeouts:[{processName:'Finance',nodeName:'Review',count:13}]})
  const view=mount(Statistics,{global})
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/definitions/options',expect.objectContaining({query:{kind:'PROCESS',page:1,pageSize:100}}))
  const dropdown=view.getComponent(ExportDropdown)
  expect(dropdown.props('disabled')).toBe(true)
  expect(view.text()).toContain('80%')
  expect(view.get('dl').findAll('dd').map(item=>item.text())).toEqual(['19','8','2','80%','0'])
  const charts=view.findAllComponents(EChart)
  expect(charts).toHaveLength(2)
  const outcomes=charts[0].props('option') as Function
  const bars=charts[1].props('option') as Function
  for (const accent of ['#e53945','#eda265']) {
    const palette={accent,good:'success',bad:'failure'}
    expect(outcomes(palette).color).toEqual([palette.good,palette.bad])
    expect(bars(palette).series[0].itemStyle.color).toBe(accent)
  }
  expect(bars({}).series[0].data).toEqual([13])
  expect(bars({}).yAxis.data).toEqual(['Review\nFinance'])
  view.getComponent(OaPicker).vm.$emit('update:modelValue','6')
  const [from,to]=view.findAllComponents(TDatePicker)
  const start=new Date('2026-01-01T01:00:00+08:00')
  const end=new Date('2026-01-23T00:00:00+08:00')
  from.vm.$emit('update:modelValue',start)
  to.vm.$emit('update:modelValue',start)
  await flushPromises()
  expect(view.text()).toContain(t('oa.deadline'))
  expect(dropdown.props('disabled')).toBe(true)
  to.vm.$emit('update:modelValue',end)
  await flushPromises()
  const query={definitionId:'6',from:start.toISOString(),to:end.toISOString()}
  expect(api).toHaveBeenLastCalledWith('/oa/instances/statistics',expect.objectContaining({query}))
  for(const format of ['xlsx','csv']){
    dropdown.vm.$emit('select',format)
    await flushPromises()
    expect(api).toHaveBeenLastCalledWith('/oa/instances/export',{blob:true,query:{...query,format}})
    expect(saveBlob).toHaveBeenCalledWith(blob,t('oa.ledger')+'.'+format)
  }
})
it('does not invent approval percentages or average durations for an empty sample',async()=>{
  api.mockImplementation(async path=>path.endsWith('/options')?page([]):
    {started:0,approved:0,rejected:0,approvalRate:null,averageHours:null,timeouts:[]})
  const view=mount(Statistics,{global})
  await flushPromises()
  expect(view.get('dl').findAll('dd').map(item=>item.text())).toEqual(['0','0','0','—','—'])
  expect(view.findComponent(EChart).exists()).toBe(false)
})

it('opens statistics only after the first sample and preserves the panel when filters change', async () => {
  const sample = {started:0,approved:0,rejected:0,timeouts:[]}
  let finish!: (value:typeof sample) => void
  api.mockImplementation(() => new Promise(resolve => { finish = resolve }))
  const view = mount(Statistics,{global:{stubs:{teleport:true,OaPicker:true,EChart:true}}})
  await flushPromises()
  expect(view.find('.page-dialog').exists()).toBe(false)
  finish(sample)
  await flushPromises()
  const panel = view.get('.page-dialog').element
  expect(view.findAll('.overview .table-empty[role=status]')).toHaveLength(2)
  view.getComponent(OaPicker).vm.$emit('update:modelValue','6')
  await flushPromises()
  expect(api).toHaveBeenCalledTimes(2)
  expect(view.get('.page-dialog').element).toBe(panel)
  finish(sample)
  await flushPromises()
  expect(view.get('.page-dialog').element).toBe(panel)
})
