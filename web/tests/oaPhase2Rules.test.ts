import { describe, it, expect } from 'vitest'
import type { OaDefinitionInput, OaNodeInput, OaTask, OaInstanceDetail } from '../src/types/v1.generated'
import { actionRequest, taskActions } from '../src/modules/oa/model/actions'
import { flowProblem, readableFields, isFallback, makeNode } from '../src/modules/oa/model/flow'
import { policyError, validBusinessKey, validHook, validRoute } from '../src/modules/oa/model/policies'
import { portableDefinition, readDefinition } from '../src/modules/oa/model/transfer'
import { prepareForm } from '../src/modules/oa/model/formModel'
import { designerGraph } from '../src/modules/oa/model/graph'
import type { BuilderField } from '../src/modules/devtools/model/formSchema'

const fields:BuilderField[]=[
  {key:'lead',label:'Lead',kind:'user',multiple:true,required:true},
  {key:'budget',label:'Budget',kind:'integer'},
  {key:'secret',label:'Private',kind:'text'},
]
const permissions={lead:'EDIT',budget:'EDIT',secret:'HIDDEN'}
const step:OaNodeInput={type:'APPROVAL',key:'review',name:'Review',mode:'OR',selector:{type:'FORM_USER',field:'lead'},
  fieldPermissions:{lead:'READONLY',budget:'EDIT',secret:'READONLY'},emptyPolicy:'ADMIN'}
const start:OaNodeInput={type:'START',key:'start',name:'Start',fieldPermissions:permissions}
const end:OaNodeInput={type:'END',key:'end',name:'End'}
const tree=[start,step,end]

describe('approval design and exchange rules',()=>{
  it('requires an internal detail URL, one business placeholder at most and a valid reference',()=>{
    for(const route of ['/orders','/orders/{businessKey}','/orders/list?id={businessKey}']) expect(validRoute(route)).toBe(true)
    for(const route of ['//elsewhere','https://elsewhere/','/a/../admin','/a/{businessKey}/{businessKey}','/a?arg=q']) expect(validRoute(route)).toBe(false)
    for(const key of ['','a/b','.','a?b','a'.repeat(129)]) expect(validBusinessKey(key)).toBe(false)
    expect(validBusinessKey('a_002.1-2')).toBe(true)
  })
  it('allows only valid form people and one explicit manager-chain endpoint',()=>{
    expect(flowProblem(tree,fields)).toBeUndefined()
    for(const selector of [{type:'MANAGER_CHAIN',levels:20},{type:'MANAGER_CHAIN',untilRoleId:'7'},
      {type:'MANAGER_CHAIN',untilPositionId:'3'},{type:'FORM_USER',field:'budget'}]) {
      expect(flowProblem([start,{...step,selector,mode:'SEQ'},end],fields)).toBeUndefined()
    }
    for(const selector of [{type:'MANAGER_CHAIN',levels:0},{type:'MANAGER_CHAIN',levels:21},{type:'MANAGER_CHAIN'},
      {type:'MANAGER_CHAIN',levels:1,untilRoleId:'7'},{type:'MANAGER_CHAIN',untilPositionId:'5',untilRoleId:'7'},
      {type:'FORM_USER',field:'secret'},{type:'FORM_USER',field:'missing'}]){
      expect(flowProblem([start,{...step,selector},end],fields)?.key).toBe('review')
    }
    const form={fields,fieldPermissions:permissions}
    const submitted=prepareForm(form,{lead:['123456789012345','13'],secret:'x'}, {})
    expect(submitted.valid).toBe(true)
    expect(submitted.data.lead).toEqual(['123456789012345','13'])
    expect(submitted.data).not.toHaveProperty('secret')
    for (const lead of [[],['1','1'],['abc'],['0'],'12']) expect(prepareForm(form,{lead},{}).valid).toBe(false)
  })
  it('joins inclusive lanes and only maps readable parent fields to a distinct subprocess',()=>{
    expect(readableFields(tree,fields).map(f=>f.key)).toEqual(['lead','budget'])
    const sub=makeNode('SUB_PROCESS',tree)
    expect(sub.subProcess).toEqual({mode:'',definitionId:''})
    sub.name='Notify'
    sub.subProcess={mode:'SYNC',definitionId:'13',fieldMap:{value:'budget'}}
    const branch:OaNodeInput={type:'INCLUSIVE',key:'choice',name:'Routing',branches:[
      {priority:5,nodes:[sub]}, {priority:2,nodes:[step],conditions:[{field:'budget',source:'FIELD',operator:'GT',value:'25'}]},
    ]}
    const nodes=[start,branch,end]
    expect(isFallback(branch,branch.branches![0])).toBe(true)
    expect(flowProblem(nodes,fields,{},'11')).toBeUndefined()
    expect(designerGraph(nodes).edges.filter(edge=>edge.targetNodeId==='end')).toHaveLength(2)
    expect(flowProblem(nodes,fields,{},'13')?.key).toBe(sub.key)
    sub.subProcess.fieldMap={value:'secret'}
    expect(flowProblem(nodes,fields,{},'11')?.key).toBe(sub.key)
    branch.branches![0].priority=2
    expect(flowProblem(nodes,fields)?.key).toBe('choice')
  })
  it('keeps voting, candidate, signature, repeat, resubmission and SLA constraints independent',()=>{
    for(const resubmitMode of ['DIRECT_BACK','RESTART']){
      expect(policyError({...step,resubmitMode,candidatePool:true,allowedActions:['APPROVE','CLAIM','UNCLAIM'],
        selfPolicy:'MANAGER',skipRepeated:true,sla:{hours:0.125,action:'ESCALATE',escalateTo:'USER',targetUserId:'12'}},fields)).toBeUndefined()
    }
    for(const change of [{candidatePool:true,mode:'AND'},{candidatePool:true,allowedActions:['APPROVE']},
      {allowedActions:['APPROVE','APPROVE']},{allowedActions:['CLAIM']},{resubmitMode:'DIRECT'},
      {signatureRequired:true,selfPolicy:'AUTO_APPROVE'},{signatureRequired:true,skipRepeated:true},
      {signatureRequired:true,sla:{hours:4,action:'AUTO_REJECT'}},
      {fieldPermissions:permissions,sla:{hours:4,action:'AUTO_APPROVE'}},
      {sla:{action:'ESCALATE',hours:2,escalateTo:'USER'}},{sla:{action:'REMIND',hours:0.0001}},
      {sla:{action:'REMIND',hours:0}},{sla:{action:'REMIND',hours:87601}}]){
      expect(policyError({...step,...change},fields),JSON.stringify(change)).toBeTruthy()
    }
    expect(policyError({...step,signatureRequired:true,sla:{hours:5,action:'REMIND'}},fields)).toBeUndefined()
  })
  it('omits secrets and versions from exchange and never carries a key to a changed webhook',()=>{
    const saved={url:'https://example.org/oa',events:['START'],hasSecret:true}
    const hook={url:saved.url,events:['START']}
    const options=[{value:'START',label:'Start'}]
    expect(validHook(hook,saved,options)).toBe(true)
    expect(validHook(hook,saved,[])).toBe(false)
    expect(validHook(hook,saved,[{...options[0],status:2}])).toBe(false)
    expect(validHook({...hook,url:saved.url+'/moved'},saved,options)).toBe(false)
    expect(validHook(null,saved,options)).toBe(true)
    for(const url of ['http://example.org','https://user@example.org','https://example.org/?secret=test','https://example.org/#test'])
      expect(validHook({...hook,url,secret:'x'.repeat(16)},undefined,options)).toBe(false)
    const def:OaDefinitionInput={code:'FORM',name:'Test',category:'TEST',bindingMode:'FORM_SCHEMA',formId:'43',status:1,nodes:tree}
    const exported=portableDefinition({...def,version:4,webhook:{...hook,secret:'x'.repeat(16)}})
    expect(exported).not.toHaveProperty('webhook')
    expect(exported).not.toHaveProperty('version')
    expect(readDefinition(JSON.stringify(exported))).toMatchObject(def)
    for(const malformed of ['{}','[',JSON.stringify({...def,version:1}),JSON.stringify({...def,webhook:hook})])
      expect(()=>readDefinition(malformed)).toThrow()
  })
})

const task:OaTask={assigneeId:'8',status:'PENDING',version:5,kind:'APPROVAL',nodeKey:'review',id:'34',claimState:'OPEN'}
const detail:OaInstanceDetail={instance:{id:'2',version:77,status:'RUNNING'},tasks:[task],
  actionPolicy:{nodeKey:'review',allowedActions:['APPROVE','CLAIM','UNCLAIM','ADD_BEFORE'],candidatePool:true}}
it('intersects server actions, claim state, task version, owner, children and role privileges',()=>{
  expect(taskActions(task,detail,'8',()=>true)).toEqual(['claim'])
  expect(taskActions(task,detail,'8',()=>false)).toEqual([])
  expect(taskActions(task,detail,'40',()=>true)).toEqual([])
  expect(taskActions({...task,claimState:'RESERVED'},detail,'8',()=>true)).toEqual([])
  const claimed={...task,claimState:'CLAIMED'}
  expect(taskActions(claimed,detail,'8',()=>true)).toEqual(['approve','add-before','unclaim'])
  expect(taskActions(claimed,{...detail,tasks:[task,{parentTaskId:task.id,status:'PENDING'}]},'8',()=>true)).not.toContain('unclaim')
  expect(taskActions(claimed,{...detail,actionPolicy:{nodeKey:'other'}},'8',()=>true)).toEqual([])
  expect(taskActions(claimed,detail,'8',code=>code==='oa.task.approve')).toEqual(['approve','unclaim'])
})
it('limits evidence to decisions, checks attachment uniqueness and posts the task version',()=>{
  const evidence={signatureFileId:'300',attachmentIds:['19','20'],comment:' ok ',targetNodeKey:'s'}
  for(const action of ['approve','reject','return'] as const)
    expect(actionRequest(action,task,evidence,{})?.body).toMatchObject({signatureFileId:'300',attachmentIds:['19','20'],version:5})
  for (const attachmentIds of [['1','1'],['0'],Array.from({length:21},(_,i)=>String(i+1))])
    expect(actionRequest('approve',task,{...evidence,attachmentIds},{})).toBeUndefined()
  for (const action of ['claim','unclaim'] as const)
    expect(actionRequest(action,task,evidence,{})).toEqual({path:'/oa/tasks/34/'+action,body:{version:5,comment:'ok'}})
})
