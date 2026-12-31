import { expect, it } from 'vitest'
import type { OaInstanceDetail, OaTask } from '../src/types/v1.generated'
import { taskActions, signTargets, assignmentExclusions, actionRequest, type ActionChoice } from '../src/modules/oa/model/actions'

const task: OaTask={id:'2', version:7, batchId:'a', nodeKey:'n1', kind:'APPROVAL', status:'PENDING', assigneeId:'10', originalUserId:'11'}
const other={...task, id:'3', assigneeId:'15',originalUserId:'15'}
const detail: OaInstanceDetail = {
  instance:{id:'1',status:'RUNNING',version:9},
  tasks:[task,other,{...other,id:'4',batchId:'b'},{...other,id:'5',kind:'DELEGATE'},
    {...other,id:'6',kind:'PRE_SIGN',parentTaskId:task.id},{...other,id:'7',kind:'POST_SIGN',parentTaskId:'3'},
    {...other,id:'8',status:'CANCELLED',assigneeId:'18',originalUserId:'18'}],
}
const all = () => true
it('limits actions to a live owned task, its kind, permissions and removable signers',()=>{
  const actions=taskActions(task,detail,'10',all)
  expect(actions).toEqual(['approve','reject','return','transfer','delegate','add-before','add-after','remove-sign','cc'])
  expect(taskActions(task,detail,'10',p=>p==='oa.task.transfer')).toEqual(['transfer'])
  expect(taskActions(task,detail,'11',all)).toEqual([])
  expect(taskActions({...task,status:'CANCELLED'},detail,'10',all)).toEqual([])
  expect(taskActions(task,{...detail,instance:{status:'WITHDRAWN'}},'10',all)).toEqual([])
  expect(taskActions({...task,kind:'DELEGATE'},detail,'10',all)).toEqual(['approve','reject','transfer','cc'])
  expect(taskActions({...task,status:'BLOCKED'},detail,'10',all)).toEqual(['remove-sign'])
  expect(signTargets(task,detail).map(t=>t.id)).toEqual(['3','6'])
  expect(signTargets({...task,status:'AFTER'},detail).map(t=>t.id)).toEqual(['6'])
  expect(new Set(assignmentExclusions(task,detail))).toEqual(new Set(['10','11','15']))
})
it('sends only the expected discriminated payload and task version for each operation',()=>{
  const choices: ActionChoice={comment:'  ok ',targetUserId:'20',targetTaskId:'3',targetNodeKey:'start',recipientIds:['22']}
  for (const [name, extra] of Object.entries({
    approve:{data:{days:1}},reject:{},return:{targetNodeKey:'start'},transfer:{targetUserId:'20'},delegate:{targetUserId:'20'},
    'add-before':{targetUserId:'20'}, 'add-after':{targetUserId:'20'}, 'remove-sign':{targetTaskId:'3'},cc:{recipientIds:['22']},
  })) {
    const action=taskActions(task,detail,'10',all).find(code=>code===name)!
    expect(actionRequest(action,task,choices,{days:1})).toEqual({path:'/oa/tasks/2/'+name,body:{version:7,comment:'ok',...extra}})
    if (!['approve','reject'].includes(name)) expect(actionRequest(action,task,{},{})).toBeUndefined()
  }
  expect(actionRequest('approve',{...task,version:undefined},{},{})).toBeUndefined()
})
