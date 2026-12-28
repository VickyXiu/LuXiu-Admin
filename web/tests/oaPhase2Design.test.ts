import { beforeEach, afterEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises, mount, enableAutoUnmount } from '@vue/test-utils'
import { nextTick, reactive } from 'vue'
import { ElButton, ElFormItem, ElMessage, ElSwitch, ElInputNumber, ElUpload, ElCheckbox, ElSelectV2 } from 'element-plus'
import { useSessionStore, type Identity } from '../src/modules/identity/stores/sessionStore'
import { t } from '../src/modules/localization/messages'
import { resetQueries } from '../src/utils/queryClient'
import { request } from '../src/utils/apiClient'
import type { OaNodeInput } from '../src/types/v1.generated'
import SysDict from '../src/components/SysDict.vue'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import Designer from '../src/modules/oa/Designer.vue'
import StepSettings from '../src/modules/oa/StepSettings.vue'
import ConditionEditor from '../src/modules/oa/ConditionEditor.vue'
import PolicySettings from '../src/modules/oa/PolicySettings.vue'
import SubProcessSettings from '../src/modules/oa/SubProcessSettings.vue'
import TransferDialog from '../src/modules/oa/TransferDialog.vue'
import OaPicker from '../src/modules/oa/OaPicker.vue'
import ProtocolChoice from '../src/modules/oa/ProtocolChoice.vue'
import UserField from '../src/modules/oa/UserField.vue'
import WebhookSettings from '../src/modules/oa/WebhookSettings.vue'

vi.mock('../src/utils/apiClient', async importOriginal => ({
  ...await importOriginal<typeof import('../src/utils/apiClient')>(), request:vi.fn(),
  readPaginationConfiguration:()=>({defaultSize:10,maxSize:100,sizes:[10,20,50,100]}),
  collectPaginatedItems:async(get:(p:number,size:number)=>Promise<{items:unknown[]}>)=>(await get(1,100)).items,
}))
const api=vi.mocked(request)
const global={stubs:{PageDialog:{template:'<section><slot/><slot name="footer"/></section>'},FlowCanvas:true,SysDict:true,OfflineIcon:true}}
const source={id:'40',name:'Expense',category:'FIN',version:5,code:'EXP',status:1,bindingMode:'CUSTOM_ROUTE',
  businessType:'ERP',detailRoute:'/orders/{businessKey}'}
const nodes=[{key:'a',name:'Start',type:'START'},{key:'b',name:'End',type:'END'}]
const button=(view:ReturnType<typeof mount>,key:string)=>view.findAllComponents(ElButton).find(item=>item.text()===t(key))!
enableAutoUnmount(afterEach)
beforeEach(()=>{
  resetQueries()
  vi.clearAllMocks()
  api.mockReset()
  setActivePinia(createPinia())
  const session=useSessionStore()
  session.current={userId:'10',originTenantId:'8',tenant:{id:'8'}} as Identity
  session.allowed=()=>true
  session.dicts={common_status:[{value:'1',label:'On'},{value:'2',label:'Off'}],oa_process_category:[{value:'FIN',label:'Finance'}]}
  vi.spyOn(ElMessage,'success').mockImplementation(()=>({close:vi.fn()}))
})
afterEach(()=>vi.restoreAllMocks())

const keyA = '885239092219973', keyB = '885239092219974', absent = '885239092219975'
const candidates = {items:[{id:keyA,name:'Alex',code:'A01'},{id:keyB,name:'Jordan'}],total:2}
it('resolves selections in their original order without echoing missing ids or rendering input controls',async()=>{
  api.mockResolvedValue({...candidates,items:[...candidates.items,{id:absent,name:absent,code:absent}]})
  const view=mount(OaPicker,{props:{kind:'APPROVER',label:'Approver',modelValue:[keyB,absent,keyA],multiple:true,readonly:true}})
  expect(view.text()).toBe('—')
  await flushPromises()
  expect(view.text()).toBe('Jordan / — / Alex')
  expect(view.findComponent(ElSelectV2).exists()).toBe(false)
  expect(view.html()).not.toMatch(/\d{15}/)
  await view.setProps({modelValue:[]})
  expect(view.text()).toBe('—')
  expect(view.emitted('update:modelValue')).toBeUndefined()
})
it('never queries inaccessible or empty design resources and safely handles a failed lookup',async()=>{
  useSessionStore().allowed=permission=>permission==='oa.monitor'
  api.mockRejectedValue(new Error('Forbidden '+keyA))
  const view=mount(OaPicker,{props:{kind:'FORM',modelValue:keyA,label:'Field',readonly:true}})
  for (const kind of ['PRINT','ORG','ROLE','POSITION','USER','CC']) {
    await view.setProps({kind})
    expect(view.text()).toBe('—')
  }
  await view.setProps({kind:'APPROVER',modelValue:null})
  await flushPromises()
  expect(api).not.toHaveBeenCalled()
  await view.setProps({modelValue:keyA})
  await flushPromises()
  expect(api).toHaveBeenCalledTimes(1)
  expect(view.text()).toBe('—')
})
it.each([false,true])('renders readable linked resources without treating print snapshot ids as template ids (version %s)',async frozen=>{
  const definition={...source,bindingMode:'FORM_SCHEMA',formId:keyA,printTemplateId:keyB}
  api.mockImplementation(async url=>{
    if(url.endsWith('/options')) return {items:[{id:keyA,name:'Travel form'},{id:keyB,name:'Travel voucher'}],total:2}
    if(url.endsWith('/fields')) return []
    return frozen ? {version:{...definition,printTemplateVersionId:absent},fields:[],nodes} : {definition,nodes}
  })
  const view=mount(Designer,{global,props:{id:'40',readonly:true,version:frozen?3:undefined}})
  await flushPromises()
  expect(view.text()).toContain('Travel form')
  expect(view.text()).toContain(frozen?t('printing.version'):'Travel voucher')
  expect(view.text()).not.toMatch(/\d{15}/)
  expect(api.mock.calls.filter(([url])=>url.endsWith('/options')).map(([,config])=>config?.query?.kind))
    .toEqual(frozen?['FORM']:['FORM','PRINT'])
})
it.each([
  { scenario:'named snapshot', id:keyB, name:'  Travel voucher v3  ', expected:'Travel voucher v3' },
  { scenario:'snapshot id only', id:keyB, name:null, expected:t('printing.version') },
  { scenario:'blank name', id:keyB, name:'  ', expected:t('printing.version') },
  { scenario:'id echoed as name', id:keyB, name:keyB, expected:t('printing.version') },
  { scenario:'unbound template', id:null, name:null, expected:'—' },
])('shows the historical print template without a live lookup for $scenario',async({id,name,expected})=>{
  useSessionStore().allowed=permission=>permission==='oa.definition.view'
  api.mockResolvedValue({version:{...source,printTemplateVersionId:id},printTemplateName:name,fields:[],nodes})
  const view=mount(Designer,{global,props:{id:'40',version:3}})
  await flushPromises()
  const template=view.findAllComponents(ElFormItem).find(item=>item.props('label')===t('oa.template'))!
  expect(template.get('.el-form-item__content').text()).toBe(expected)
  expect(view.text()).not.toMatch(/\d{15}/)
  expect(api.mock.calls.map(([url])=>url)).toEqual(['/oa/definitions/40/versions/3'])
})
it.each([
  ['APPROVAL','USER','APPROVER'],['CC','USER','CC'],['APPROVAL','ROLE','ROLE'],['APPROVAL','POSITION','POSITION'],
  ['APPROVAL','MANAGER_CHAIN','ROLE'],['APPROVAL','MANAGER_CHAIN','POSITION'],
])('looks up %s %s through the %s directory in read-only nodes',async(type,selectorType,kind)=>{
  api.mockResolvedValue(candidates)
  const chain=selectorType==='MANAGER_CHAIN'
  const selector=chain ? {type:selectorType,[kind==='ROLE'?'untilRoleId':'untilPositionId']:keyB} : {type:selectorType,ids:[keyA,keyB]}
  const step={type,key:'review',name:'Review',selector}
  const view=mount(StepSettings,{global,props:{step,fields:[],tree:[step],readonly:true}})
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/definitions/options',expect.objectContaining({query:expect.objectContaining({kind})}))
  expect(view.getComponent(OaPicker).text()).toBe(chain?'Jordan':'Alex / Jordan')
  expect(view.text()).not.toMatch(/\d{15}/)
})
it('resolves the SLA target and historical subprocess without fetching child fields or restricting to active definitions',async()=>{
  api.mockResolvedValue(candidates)
  const sla={hours:12,action:'ESCALATE',escalateTo:'USER',targetUserId:keyB}
  const policy=mount(PolicySettings,{global,props:{step:{key:'check',type:'APPROVAL',name:'Check',sla},readonly:true}})
  const process=mount(SubProcessSettings,{global,props:{link:{definitionId:keyA,mode:'SYNC'},fields:[],readonly:true}})
  await flushPromises()
  expect(policy.getComponent(OaPicker).text()).toBe('Jordan')
  expect(process.getComponent(OaPicker).text()).toBe('Alex')
  expect(api).toHaveBeenCalledTimes(2)
  expect(api).toHaveBeenCalledWith('/oa/definitions/options',expect.objectContaining({query:{kind:'PROCESS',page:1,pageSize:100}}))
})
it.each(['ORG','POSITION'])('uses a read-only label instead of a numeric input for %s conditions',async source=>{
  api.mockResolvedValue(candidates)
  const view=mount(ConditionEditor,{global,props:{rule:{source,operator:'EQ',value:keyA},fields:[],readonly:true}})
  await flushPromises()
  expect(view.getComponent(OaPicker).props('kind')).toBe(source)
  expect(view.getComponent(OaPicker).text()).toBe('Alex')
  expect(view.html()).not.toContain(keyA)
})

it.each([false,true])('saves a custom route without form data or echoed secrets, clearing webhook only on explicit removal (%s)',async remove=>{
  api.mockImplementation(async url=>url.endsWith('options')?{items:[],total:0}:{definition:source,nodes,
    webhook:{url:'https://test.example/oa',events:['APPROVE'],hasSecret:true}})
  const view=mount(Designer,{global,props:{id:'40'}})
  await flushPromises()
  expect(view.findAllComponents(OaPicker).map(p=>p.props('kind'))).toEqual(['PRINT'])
  const input=(label:string)=>view.get('input[aria-label="'+t(label)+'"]')
  expect((input('oa.hookSecret').element as HTMLInputElement).value).toBe('')
  await input('oa.detailRoute').setValue('//outside')
  await button(view,'oa.draft').trigger('click')
  await vi.waitFor(()=>expect(view.text()).toContain(t('error.OA_BINDING_INVALID')))
  expect(api.mock.calls.some(([,options])=>options?.method==='PUT')).toBe(false)
  await input('oa.detailRoute').setValue('/orders/{businessKey}')
  if (remove) view.getComponent(WebhookSettings).getComponent(ElSwitch).vm.$emit('update:modelValue',false)
  await nextTick()
  await button(view,'oa.draft').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenLastCalledWith('/oa/definitions/40',{method:'PUT',body:expect.objectContaining({
    version:5,bindingMode:'CUSTOM_ROUTE',businessType:'ERP',detailRoute:'/orders/{businessKey}',
  })})
  const body=api.mock.calls.at(-1)![1]?.body
  expect(body).not.toHaveProperty('formId')
  if(remove) expect(body).toHaveProperty('webhook',null)
  else expect(body).not.toHaveProperty('webhook')
  expect(view.emitted('saved')).toHaveLength(1)
})
it('does not implicitly choose a manager endpoint, a resubmission strategy or an allowed action',async()=>{
  api.mockResolvedValue({items:[],total:0})
  const step=reactive<OaNodeInput>({type:'APPROVAL',key:'k',name:'Initial',mode:'OR'})
  const view=mount(StepSettings,{global,props:{step,fields:[],tree:[step],readonly:false}})
  const choice=(group:string)=>view.findAllComponents(ProtocolChoice).find(c=>c.props('group')===group)!
  const toggle=(label:string)=>view.findAllComponents(ElSwitch).find(s=>s.props('ariaLabel')===t(label))!
  choice('selector').vm.$emit('update:modelValue','MANAGER_CHAIN')
  await nextTick()
  expect(step.selector).toEqual({type:'MANAGER_CHAIN'})
  choice('until').vm.$emit('update:modelValue','ROLE')
  await nextTick()
  view.getComponent(OaPicker).vm.$emit('update:modelValue','101')
  expect(step.selector?.untilRoleId).toBe('101')
  choice('until').vm.$emit('update:modelValue','POSITION')
  await nextTick()
  expect(step.selector).toEqual({type:'MANAGER_CHAIN'})
  expect(step.resubmitMode).toBeUndefined()
  choice('resubmit').vm.$emit('update:modelValue','DIRECT_BACK')
  toggle('oa.candidatePool').vm.$emit('update:modelValue',true)
  toggle('oa.allowedActions').vm.$emit('update:modelValue',true)
  await nextTick()
  expect(step.allowedActions).toEqual([])
  toggle('oa.claim').vm.$emit('update:modelValue',true)
  toggle('oa.approve').vm.$emit('update:modelValue',true)
  toggle('oa.signatureRequired').vm.$emit('update:modelValue',true)
  expect(step).toMatchObject({allowedActions:['CLAIM','APPROVE'],candidatePool:true,signatureRequired:true,resubmitMode:'DIRECT_BACK'})
  choice('mode').vm.$emit('update:modelValue','SEQ')
  expect(step.candidatePool).toBeUndefined()
  expect(step.allowedActions).toEqual(['APPROVE'])
  view.getComponent(PolicySettings).getComponent(ElInputNumber).vm.$emit('update:modelValue',3.5)
  await nextTick()
  expect(step.sla).toEqual({hours:3.5,action:''})
  choice('timeout').vm.$emit('update:modelValue','ESCALATE')
  await nextTick()
  choice('escalate').vm.$emit('update:modelValue','MANAGER')
  expect(step.sla).toMatchObject({hours:3.5,action:'ESCALATE',escalateTo:'MANAGER'})
  choice('timeout').vm.$emit('update:modelValue','REMIND')
  expect(step.sla).toEqual({hours:3.5,action:'REMIND'})
})
it('offers only active published subprocesses, omits self and reads field permissions from the published version',async()=>{
  api.mockImplementation(async key=>key.endsWith('options')?{items:[{id:'40',name:'Self'},{id:'41',name:'Child'}],total:2}:
    key.endsWith('/41')?{definition:{publishedVersion:3}}:{fields:[{key:'reason',label:'Reason',kind:'text',required:true},
      {key:'hidden',label:'Invisible',kind:'text'}],nodes:[{fieldPermissions:{reason:'EDIT',hidden:'HIDDEN'}}]})
  const link=reactive({definitionId:'',mode:''})
  const view=mount(SubProcessSettings,{global,props:{link,definitionId:'40',fields:[{key:'from',kind:'text',label:'From'}],readonly:false}})
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/definitions/options',expect.objectContaining({query:expect.objectContaining({kind:'PROCESS',status:1})}))
  expect(view.getComponent(ElSelectV2).props('options')).toEqual([{value:'41',label:'Child',name:'Child'}])
  view.getComponent(OaPicker).vm.$emit('update:modelValue','41')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/oa/definitions/41/versions/3',expect.anything())
  expect(view.text()).toContain('Reason')
  expect(view.text()).not.toContain('Invisible')
  view.findAllComponents(AdaptiveSelect).at(-1)!.vm.$emit('update:modelValue','from')
  expect(link).toMatchObject({definitionId:'41',fieldMap:{reason:'from'}})
})
it('keeps a people field empty until explicitly chosen and avoids loading tenant users with monitor-only access',async()=>{
  api.mockResolvedValue({items:[{id:'19',name:'Rose'}],total:1})
  const field={kind:'user' as const,label:'Approver',key:'manager',multiple:true}
  const view=mount(UserField,{props:{field}})
  await flushPromises()
  expect(view.emitted('update:modelValue')).toBeUndefined()
  expect(view.getComponent(ElSelectV2).props('options')).toEqual([{value:'19',label:'Rose',name:'Rose'}])
  view.unmount()
  api.mockClear()
  useSessionStore().allowed=permission=>permission==='oa.monitor'
  const restricted=mount(UserField,{props:{field,readonly:true,modelValue:['19']}})
  await flushPromises()
  expect(restricted.text()).toBe('—')
  expect(api).not.toHaveBeenCalled()
})
it('does not allow repeated codes on import and can detach the original print binding',async()=>{
  api.mockResolvedValue({})
  const view=mount(TransferDialog,{global})
  const file={code:'ERPX',name:'Expense',category:'FIN',status:1,nodes,formId:'7',printTemplateId:'8',bindingMode:'FORM_SCHEMA'}
  const raw=new File([JSON.stringify(file)],'flow.json')
  await view.getComponent(ElUpload).props('onChange')!({name:raw.name,raw} as any,[])
  await nextTick()
  const code=view.get('input[aria-label="'+t('oa.processCode')+'"]')
  await code.setValue(file.code)
  await button(view,'form.confirm').trigger('click')
  expect(api).not.toHaveBeenCalled()
  await code.setValue('ERP_NEW')
  view.getComponent(ElCheckbox).vm.$emit('update:modelValue',true)
  await button(view,'form.confirm').trigger('click')
  const {printTemplateId,...rest}=file
  expect(api).toHaveBeenCalledWith('/oa/definitions/import',{method:'POST',body:{...rest,code:'ERP_NEW'}})
})
it('clones only an explicit code, name, status and source revision',async()=>{
  api.mockResolvedValue({})
  const view=mount(TransferDialog,{global,props:{source}})
  expect(view.getComponent(SysDict).props('modelValue')).toBeUndefined()
  const [code,name]=view.findAll('input')
  await code.setValue('EXP_2')
  await name.setValue('Secondary')
  await button(view,'form.confirm').trigger('click')
  expect(api).not.toHaveBeenCalled()
  view.getComponent(SysDict).vm.$emit('update:modelValue',2)
  await button(view,'form.confirm').trigger('click')
  expect(api).toHaveBeenCalledWith('/oa/definitions/40/clone',{method:'POST',body:{code:'EXP_2',name:'Secondary',status:2,version:5}})
})
