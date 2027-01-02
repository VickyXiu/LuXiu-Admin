import AdaptiveSelect from '../src/components/AdaptiveSelect'
import { beforeEach, afterEach, expect, it, vi } from 'vitest'
import { setupOaSession } from './oaSession'
import { flushPromises, mount, enableAutoUnmount } from '@vue/test-utils'
import { nextTick } from 'vue'
import { Button as TButton, ColorPicker as TColorPicker, Slider as TSlider, MessagePlugin, Upload as TUpload, Checkbox as TCheckbox } from 'tdesign-vue-next'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import { resetQueries } from '../src/utils/queryClient'
import { request, saveBlob } from '../src/utils/apiClient'
import ActionDialog from '../src/modules/oa/components/ActionDialog.vue'
import ApprovalDetail from '../src/modules/oa/components/ApprovalDetail.vue'
import ApprovalCenter from '../src/modules/oa/pages/ApprovalCenterPage.vue'
import BatchApproval from '../src/modules/oa/components/BatchApproval.vue'
import Comments from '../src/modules/oa/components/Comments.vue'
import RecordEvidence from '../src/modules/oa/components/RecordEvidence.vue'
import SignatureInput from '../src/modules/oa/components/SignatureInput.vue'
import StartDialog from '../src/modules/oa/components/StartDialog.vue'
import RouteSteps from '../src/modules/oa/components/RouteSteps.vue'

vi.mock('../src/utils/apiClient', async importOriginal => ({
  ...await importOriginal<typeof import('../src/utils/apiClient')>(), request:vi.fn(), saveBlob:vi.fn(),
  readPaginationConfiguration:()=>({defaultSize:10,maxSize:100,sizes:[10,20,50,100]}),
}))
const ink=vi.hoisted(()=>({strokes:[] as unknown[], saved:vi.fn(), end:()=>{}, off:vi.fn(), created:vi.fn()}))
vi.mock('signature_pad',()=>({default:class {
  constructor(el:HTMLCanvasElement,options:unknown){ ink.created(el,options); ink.saved(this) }
  on(){}
  off(){ink.off()}
  clear(){ink.strokes=[]}
  toData(){return ink.strokes}
  fromData(value:unknown[]){ink.strokes=value}
  addEventListener(event:string,callback:()=>void){ if(event==='endStroke') ink.end=callback }
  removeEventListener(){}
  isEmpty(){return !ink.strokes.length}
}}))

const api=vi.mocked(request)
const global={stubs:{PageDialog:{template:'<section><slot/><slot name="footer"/></section>'},OfflineIcon:true}}
const task={id:'2',assigneeId:'10',assigneeName:'April',version:8,nodeName:'Review',nodeKey:'review',status:'PENDING',kind:'APPROVAL',activatedAt:'2026-12-01T00:00:00Z'}
const instance={id:'1',title:'Travel',initiatorId:'7',initiatorName:'Taylor',status:'RUNNING',version:3}
const detail={instance,tasks:[task],actionPolicy:{nodeKey:'review',allowedActions:['CLAIM','APPROVE','UNCLAIM']}}
const page=(items:unknown[])=>({items,total:items.length,pageSize:10,page:1})
const button=(view:ReturnType<typeof mount>,key:string)=>view.findAllComponents(TButton).find(item=>item.text()===t(key))!
enableAutoUnmount(afterEach)
beforeEach(()=>{
  resetQueries()
  vi.clearAllMocks()
  api.mockReset()
  setupOaSession()
  vi.spyOn(MessagePlugin, 'success')
  vi.spyOn(MessagePlugin, 'error')
  ink.strokes=[]
})
afterEach(()=>{vi.useRealTimers();vi.restoreAllMocks()})

it.each([
  ['zh-CN','自动同意','自动去重跳过'],
  ['en-US','Approve automatically','Auto-skipped (duplicate)'],
])('distinguishes self approval from duplicate skips in the %s route preview',(locale,approved,skipped)=>{
  const original=localeState.code
  try {
    localeState.code=locale
    const person={id:'10',name:'April'}
    const view=mount(RouteSteps,{props:{steps:[
      {nodeKey:'first',type:'APPROVAL',autoApproved:[person],autoSkipped:[]},
      {nodeKey:'second',type:'APPROVAL',autoApproved:[],autoSkipped:[person]},
      {nodeKey:'third',type:'APPROVAL',autoApproved:[person],autoSkipped:[{id:'13',name:'Taylor'}]},
    ]}})
    const [first,second,third]=view.findAll('.t-timeline-item').map(row=>row.text())
    expect(first).toContain(approved+' · April')
    expect(first).not.toContain(skipped)
    expect(second).toContain(skipped+' · April')
    expect(second).not.toContain(approved)
    expect(third).toContain(approved+' · April')
    expect(third).toContain(skipped+' · Taylor')
  } finally { localeState.code=original }
})

it('debounces the route preview, uses the same custom binding when starting and suppresses invalid requests',async()=>{
  vi.useFakeTimers({toFake:['setTimeout','clearTimeout']})
  api.mockResolvedValueOnce({version:{definitionId:'8',versionNo:6,bindingMode:'CUSTOM_ROUTE',businessType:'TRIP'}})
    .mockResolvedValueOnce([{nodeKey:'a',type:'INCLUSIVE',name:'Review',branches:[0,2],
      children:[{name:'Budget',type:'APPROVAL',approvers:[{name:'Alice'}],copies:[{name:'Bob'}],
        autoApproved:[{name:'Eve'}],autoSkipped:[{name:'Taylor'}]}]}])
    .mockResolvedValueOnce({})
  const view=mount(StartDialog,{global,props:{definitionId:'8'}})
  await flushPromises()
  expect(view.text()).not.toContain('TRIP')
  expect(view.text()).toContain(t('oa.businessKey'))
  const [title,key]=view.findAll('input')
  await title.setValue('Office')
  await key.setValue('invalid/')
  await vi.advanceTimersByTimeAsync(400)
  expect(api).toHaveBeenCalledTimes(1)
  await key.setValue('TRIP')
  await key.setValue('TRIP.23')
  await vi.advanceTimersByTimeAsync(500)
  await flushPromises()
  const payload={businessKey:'TRIP.23',businessType:'TRIP',processVersion:6,data:{}}
  expect(api).toHaveBeenCalledWith('/oa/definitions/8/preview-route',expect.objectContaining({method:'POST',body:expect.objectContaining(payload)}))
  for (const value of ['Alice','Bob',t('oa.timeout.AUTO_APPROVE')+' · Eve',t('oa.autoSkip')+' · Taylor',t('oa.lane',{n:3})]) {
    expect(view.text()).toContain(value)
  }
  await button(view,'oa.submit').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/oa/instances',{method:'POST',body:expect.objectContaining({...payload,title:'Office',definitionId:'8'})})
})

it('claims an open offer using its own version, then refetches before enabling unclaim and voting',async()=>{
  api.mockResolvedValueOnce({...detail,tasks:[{...task,claimState:'OPEN'}]}).mockResolvedValueOnce({})
    .mockResolvedValueOnce({...detail,tasks:[{...task,version:9,claimState:'CLAIMED'}]}).mockResolvedValueOnce({})
  const view=mount(ApprovalDetail,{global,props:{reference:{context:'task',id:'2'}}})
  await flushPromises()
  expect(button(view,'oa.approve')).toBeUndefined()
  await button(view,'oa.claim').trigger('click')
  await view.getComponent(ActionDialog).get('textarea').setValue('  Claiming for review  ')
  await button(view,'form.confirm').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/tasks/2/claim',{method:'POST',body:{version:8,comment:'Claiming for review'}})
  expect(button(view,'oa.approve')).toBeDefined()
  expect(button(view,'oa.reject')).toBeUndefined()
  await button(view,'oa.unclaim').trigger('click')
  await button(view,'form.confirm').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/tasks/2/unclaim',{method:'POST',body:{version:9,comment:null}})
  expect(view.emitted('changed')).toHaveLength(2)
})
it('shows the reserved status once when another candidate has claimed the task', async()=>{
  api.mockResolvedValueOnce({...detail,tasks:[{...task,status:'RESERVED',claimState:'RESERVED'}]})
  const view=mount(ApprovalDetail,{global,props:{reference:{context:'task',id:'2'}}})
  await flushPromises()
  expect(view.text().split(t('oa.state.RESERVED'))).toHaveLength(2)
  for (const key of ['oa.approve','oa.claim','oa.unclaim']) expect(button(view,key)).toBeUndefined()
})
it('lazy-loads signature_pad, uses its stroke history and releases handlers',async()=>{
  const view=mount(SignatureInput,{props:{disabled:false}})
  await flushPromises()
  expect(ink.created).toHaveBeenCalledWith(view.get('canvas').element,{backgroundColor:'rgba(0,0,0,0)'})
  ink.strokes=[{},{}];ink.end()
  view.getComponent(TColorPicker).vm.$emit('update:modelValue','#223344')
  view.getComponent(TSlider).vm.$emit('update:modelValue',6)
  await nextTick()
  expect(ink.saved.mock.calls[0][0]).toMatchObject({penColor:'#223344',maxWidth:6})
  await button(view,'notice.undo').trigger('click')
  expect(ink.strokes).toHaveLength(1)
  await button(view,'appearance.clear').trigger('click')
  expect(ink.strokes).toHaveLength(0)
  expect(view.emitted('change')?.at(-1)).toEqual([false])
  view.unmount()
  expect(ink.off).toHaveBeenCalled()
})
it('requires a real signature, retains the sketch on upload failure and submits only returned evidence IDs',async()=>{
  vi.spyOn(HTMLCanvasElement.prototype,'toBlob').mockImplementation((callback,type)=>callback(new Blob(['png'],{type})))
  api.mockResolvedValueOnce({...detail,actionPolicy:{...detail.actionPolicy,signatureRequired:true}})
    .mockResolvedValueOnce({id:'15'}).mockRejectedValueOnce(new Error('offline')).mockResolvedValueOnce({id:'16'}).mockResolvedValueOnce({})
  const view=mount(ApprovalDetail,{global,props:{reference:{context:'task',id:'2'}}})
  await flushPromises()
  expect(ink.created).not.toHaveBeenCalled()
  await button(view,'oa.approve').trigger('click')
  await flushPromises()
  const confirm=button(view,'form.confirm')
  expect(confirm.attributes('disabled')).toBeDefined()
  const upload=view.getComponent(TUpload)
  upload.vm.$emit('select-change',[new File(['abc'],'details.pdf')])
  await flushPromises()
  expect(view.text()).toContain('details.pdf')
  ink.strokes=[{}];ink.end()
  await nextTick()
  expect(confirm.attributes('disabled')).toBeUndefined()
  await confirm.trigger('click')
  await flushPromises()
  expect(MessagePlugin.error).toHaveBeenCalled()
  expect(view.findComponent(ActionDialog).exists()).toBe(true)
  expect(api.mock.calls.filter(([key])=>key.endsWith('/approve'))).toHaveLength(0)
  await confirm.trigger('click')
  await flushPromises()
  const files=api.mock.calls.filter(([key])=>key.endsWith('/evidence')).map(([,args])=>(args?.body as FormData).get('file') as File)
  expect(files.map(f=>f.name)).toEqual(['details.pdf','signature.png','signature.png'])
  expect(files[2].type).toBe('image/png')
  expect(api).toHaveBeenCalledWith('/oa/tasks/2/approve',{method:'POST',body:expect.objectContaining({version:8,attachmentIds:['15'],signatureFileId:'16'})})
})
it('loads evidence using the request scope and the server file name, with no ID in visible text',async()=>{
  const file=new Blob(['test'])
  api.mockImplementationOnce(async(_,opt)=>{opt?.onDownloadName?.('budget.pdf');return file})
  const view=mount(RecordEvidence,{props:{instanceId:'1',record:{attachmentIds:['123456789012345']},monitor:true}})
  expect(view.text()).not.toContain('123456789012345')
  await view.get('button').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/instances/1/evidence/123456789012345',expect.objectContaining({query:{scope:'ALL'},blob:true}))
  expect(saveBlob).toHaveBeenCalledWith(file,'budget.pdf')
})
it('loads and posts plain-text comments with deduplicated active participants and monitor scope',async()=>{
  api.mockResolvedValueOnce(page([{createdByName:'Taylor',content:'<b>plain</b>',mentions:[{id:'10',name:'April'}]}]))
    .mockResolvedValueOnce({}).mockResolvedValueOnce(page([]))
  const view=mount(Comments,{props:{detail:{...detail,tasks:[task,{...task,activatedAt:undefined,assigneeId:'88'}],
    copies:[{recipientId:'22',recipientName:'Fin'},{recipientId:'7',recipientName:'Taylor'}]},monitor:true}})
  await flushPromises()
  expect(view.text()).toContain('<b>plain</b>')
  expect(view.text()).toContain('@April')
  const select=view.getComponent(AdaptiveSelect)
  expect(select.props('options')!.map(o=>o.value)).toEqual(['7','10','22'])
  select.vm.$emit('update:modelValue',['22'])
  await view.get('textarea').setValue('  Can you review this? ')
  await button(view,'oa.addComment').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/instances/1/comments',{method:'POST',query:{scope:'ALL'},body:{content:'Can you review this?',mentionUserIds:['22']}})
  expect(view.emitted('draft')?.at(-1)).toEqual([false,false])
  expect(view.get('textarea').element.value).toBe('')
})
it('selects only eligible pending tasks and preserves review rows while refreshing a partial batch result',async()=>{
  const items=[task,{...task,id:'3',version:4},{...task,id:'4',version:2},{...task,id:'5',claimState:'OPEN'}]
    .map(task=>({task,instance:{...instance,title:instance.title+task.id}}))
  api.mockResolvedValueOnce(page(items)).mockResolvedValueOnce([
    {taskId:'2',status:'APPROVED'},{taskId:'3',status:'SKIPPED',errorCode:'OA_SIGNATURE_REQUIRED'},
    {taskId:'4',status:'FAILED',errorCode:'OA_TASK_CLOSED'},
  ]).mockResolvedValueOnce(page([]))
  const view=mount(ApprovalCenter,{props:{section:'tasks'},global})
  await flushPromises()
  const select=view.findAllComponents(TCheckbox).find(c=>c.text()===t('oa.pickPage'))!
  select.vm.$emit('change',true)
  await nextTick()
  await view.findAllComponents(TButton).find(b=>b.text().startsWith(t('oa.batchApprove')))!.trigger('click')
  const batch=view.getComponent(BatchApproval)
  await batch.get('textarea').setValue(' Reviewed ')
  await batch.findAllComponents(TButton).find(b=>b.text()===t('oa.approve'))!.trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/tasks/batch-approve',{method:'POST',body:{items:[
    {taskId:'2',version:8},{taskId:'3',version:4},{taskId:'4',version:2}],comment:'Reviewed'}})
  expect(batch.text()).toContain('Travel3')
  for(const key of ['oa.batch.APPROVED','oa.batch.SKIPPED','oa.batch.FAILED','error.OA_SIGNATURE_REQUIRED','error.OA_TASK_CLOSED'])
    expect(batch.text()).toContain(t(key))
  expect(batch.emitted('changed')).toHaveLength(1)
})

it.each([['APP-1024','APP-1024'],['885239092219973','—']])('shows only the readable custom-route reference for %s',async(businessKey, label)=>{
  api.mockResolvedValueOnce({...detail,instance:{...instance,bindingMode:'CUSTOM_ROUTE',businessType:'INTERNAL_TRIP',businessKey}})
  const view=mount(ApprovalDetail,{global,props:{reference:{context:'task',id:'2'}}})
  await flushPromises()
  expect(view.text()).toContain(t('oa.businessKey')+' · '+label)
  expect(view.text()).not.toContain('INTERNAL_TRIP')
  expect(view.text()).not.toContain('885239092219973')
})
