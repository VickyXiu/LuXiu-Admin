import { expect, it } from 'vitest'
import { findStep, flowProblem, makeNode, type Step, validateRule } from '../src/modules/oa/flow'
import { designerGraph, graphLayout } from '../src/modules/oa/graph'
import { t } from '../src/modules/localization/messages'
import type { BuilderField } from '../src/modules/devtools/formSchema'

const fields: BuilderField[] = [
  {key:'cost',kind:'integer',label:'Cost'},
  {key:'project',kind:'select',label:'Project',options:[{label:'Travel',value:'T'}]},
  {key:'frozen',kind:'text',label:'Locked',disabled:true},
]
const perms={cost:'EDIT',project:'READONLY',frozen:'HIDDEN'}
const approval=(key:string):Step=>({key,name:key,type:'APPROVAL',selector:{type:'ROLE',ids:['42']},emptyPolicy:'MANAGER',mode:'OR',fieldPermissions:perms})
const flow=(middle:Step[]):Step[]=>[
  {key:'s',type:'START',name:'Apply',fieldPermissions:perms},...middle,{key:'e',type:'END',name:'End'},
]
it('locates the exact branch that requires a dropdown before dictionary comparisons',()=>{
  const tree=flow([{key:'gate',type:'CONDITION',name:'Travel cost',branches:[
    {priority:1,nodes:[approval('a')]},
    {priority:0,conditions:[{source:'DICT',operator:'',value:''}],nodes:[approval('b')]},
  ]}])
  const issue=flowProblem(tree,fields.map(field=>({...field,options:undefined})))
  expect(issue).toEqual({key:'gate',lane:1,message:['Travel cost',t('oa.lane',{n:2}),t('oa.noDictionaryField')].join(' · ')})
})
it('builds a nested approval tree with explicit user choices, stable branch order and shared joins',()=>{
  const tree=flow([{key:'gate',type:'CONDITION',name:'Amount',branches:[
    {priority:0,conditions:[{source:'FIELD',field:'cost',operator:'GE',value:'1.50'}],nodes:[{key:'fork',name:'Parallel',type:'PARALLEL',
      branches:[{nodes:[approval('a1'),approval('a2')]},{nodes:[approval('a3')]}]}]},
    {priority:1,conditions:[],nodes:[approval('b')]},
  ]},approval('c')])
  expect(flowProblem(tree,fields)).toBeUndefined()
  expect(findStep(tree,'a2')?.siblings.map(s=>s.key)).toEqual(['a1','a2'])
  const graph=designerGraph(tree)
  expect(graph.edges.filter(e=>e.targetNodeId==='c').map(e=>e.sourceNodeId)).toEqual(['a2','a3','b'])
  const laid=graphLayout(graph)
  expect(new Set(laid.nodes.map(n=>[n.x,n.y].join())).size).toBe(laid.nodes.length)
  for(const edge of graph.edges) {
    const y=(id:string)=>laid.nodes.find(n=>n.id===id)!.y
    expect(y(edge.sourceNodeId)).toBeLessThan(y(edge.targetNodeId))
  }
  tree[1].branches![1].priority=0
  expect(flowProblem(tree,fields)?.key).toBe('gate')
  const blank=makeNode('APPROVAL',tree)
  expect(blank.selector).toBeUndefined()
  expect(blank.emptyPolicy).toBeUndefined()
  expect(blank.mode).toBeUndefined()
  expect(blank.fieldPermissions).toEqual({})
})
it('requires complete access maps, approvers, ratio and level, enforces immutable and CC permissions',()=>{
  const invalid=(changes:Partial<Step>)=>expect(flowProblem(flow([{...approval('a'),...changes}]),fields)).toBeTruthy()
  for(const changes of [
    {type:'CC'},{fieldPermissions:{...perms,frozen:'EDIT'}},{mode:'RATIO',ratio:101},{mode:'RATIO',ratio:0},
    {mode:'SEQ',ratio:20},{selector:{type:'MANAGER',levels:21}},{selector:{type:'USER',ids:[]}},
    {selector:{type:'SELF_SELECT',ids:['123']}},{emptyPolicy:''},{fieldPermissions:{cost:'EDIT'}},{key:'S'},
  ]) invalid(changes)
  for (const type of ['MANAGER','MANAGER_CHAIN','ORG_LEADER','SELF_SELECT','ROLE','POSITION','USER']) {
    const selector={type,...(type.startsWith('MANAGER')?{levels:2}:['ROLE','POSITION','USER'].includes(type)?{ids:['42']}: {})}
    expect(flowProblem(flow([{...approval('a'),mode:'RATIO',ratio:80,selector}]),fields)).toBeUndefined()
  }
  expect(flowProblem(flow([]),fields)).toBeTruthy()
})
it('allows only active dictionary and form option intersections and exact organization/position operators',()=>{
  const dicts={purpose:[{label:'Travel',value:'T'},{label:'Other',value:'X'}]}
  const rule={source:'DICT',dictCode:'purpose',field:'project',operator:'EQ',value:'T'}
  expect(validateRule(rule,fields,dicts)).toBe(true)
  expect(validateRule({...rule,value:'X'},fields,dicts)).toBe(false)
  expect(validateRule({...rule,operator:'LE'},fields,dicts)).toBe(false)
  expect(validateRule({...rule,field:'cost'},fields,dicts)).toBe(false)
  expect(validateRule(rule,fields,{purpose:[{label:'Travel',value:'T',status:2}]})).toBe(false)
  for(const source of ['ORG','POSITION']){
    expect(validateRule({source,operator:'EQ',value:'998'},fields,dicts)).toBe(true)
    expect(validateRule({source,operator:'GT',value:'998'},fields,dicts)).toBe(false)
  }
})
