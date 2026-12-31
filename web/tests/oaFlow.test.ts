import { expect, it } from 'vitest'
import { findStep, flowProblem, makeNode, type Step, validateRule } from '../src/modules/oa/model/flow'
import { designerGraph, graphLayout, stepSize } from '../src/modules/oa/model/graph'
import { t } from '../src/modules/configuration/composables/messageStore'
import type { BuilderField } from '../src/modules/devtools/model/formSchema'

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

it('separates disconnected projection nodes, ignores redacted links and rejects circular flows',()=>{
  const nodes=[approval('a'),approval('b'),approval('c')]
  const edge=(sourceNodeId:string,targetNodeId:string)=>({sourceNodeId,targetNodeId})
  const layout=graphLayout({nodes,edges:[edge('a','b'),edge('hidden','c')]})
  expect(layout.edges).toHaveLength(1)
  expect(layout.nodes.map(node=>node.id).sort()).toEqual(['a','b','c'])
  expect(new Set(layout.nodes.map(n=>[n.x,n.y].join())).size).toBe(3)
  for (const edges of [[edge('a','b'),edge('b','a')],[edge('a','a')]]) {
    expect(graphLayout({nodes,edges})).toEqual({nodes:[],edges:[]})
  }
  expect(graphLayout({nodes:[],edges:[]})).toEqual({nodes:[],edges:[]})
})

it('keeps uneven lanes aligned and routes subprocess and parallel joins around the cards',()=>{
  const sub:Step={key:'review',type:'SUB_PROCESS',name:'Review'}
  const diagram=designerGraph(flow([{key:'route',type:'CONDITION',name:'Route',branches:[
    {nodes:[{key:'fork',type:'PARALLEL',name:'Check',branches:[
      {nodes:[approval('a'),sub]},{nodes:[approval('b')]},
    ]}]},{nodes:[approval('c')]},
  ]},approval('join')]))
  const {nodes,edges}=graphLayout(diagram)
  expect(nodes.map(n=>n.properties)).toEqual(expect.arrayContaining(diagram.nodes))
  expect(edges).toHaveLength(diagram.edges.length)
  for(const parent of ['route','fork']) {
    const [first,second]=nodes.filter(n=>n.properties.parent===parent)
    expect(first.y).toBe(second.y)
    expect(first.x).toBeLessThan(second.x)
  }
  const {width,height}=stepSize
  for (const [i,a] of nodes.entries()) for (const b of nodes.slice(i+1)) {
    expect(Math.abs(a.x-b.x)>=width || Math.abs(a.y-b.y)>=height).toBe(true)
  }
  for(const edge of edges) {
    const from=nodes.find(n=>n.id===edge.sourceNodeId)!
    const to=nodes.find(n=>n.id===edge.targetNodeId)!
    expect(edge.pointsList[0]).toEqual({x:from.x,y:from.y+height/2})
    expect(edge.pointsList.at(-1)).toEqual({x:to.x,y:to.y-height/2})
    for(const [i,p] of edge.pointsList.slice(1).entries()) {
      const prev=edge.pointsList[i]
      expect(p.y).toBeGreaterThanOrEqual(prev.y)
      for (const n of nodes) {
        expect(Math.max(p.x,prev.x)<=n.x-width/2 || Math.min(p.x,prev.x)>=n.x+width/2 ||
          p.y<=n.y-height/2 || prev.y>=n.y+height/2).toBe(true)
      }
    }
  }
})
