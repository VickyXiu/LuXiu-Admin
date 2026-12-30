import { t } from '../localization/messages'
import { isFallback, type Step } from './flow'

export interface Card {
  key:string
  type:string
  name:string
  status?:string
  subtitle?:string
  parent?:string
  lane?:number
}
interface Link { sourceNodeId:string; targetNodeId:string }
export interface Diagram { nodes:Card[]; edges:Link[] }
export const branchKey = (step:string,index:number) => '#lane:' + step + ':' + index

export function designerGraph(tree:Step[]):Diagram {
  const nodes:Card[] = [], edges:Link[] = []
  function visit(sequence:Step[], incoming:string[]) {
    let ends = incoming
    for (const step of sequence) {
      const { key,type,name } = step
      nodes.push({ key,type,name,subtitle:[
        step.selector?.type && t('oa.selector.'+step.selector.type, {}, '—'),
        step.mode && t('oa.mode.'+step.mode, {}, '—'),
      ].filter(Boolean).join(' · ') })
      for (const sourceNodeId of ends) edges.push({sourceNodeId,targetNodeId:key})
      ends = [key]
      if (step.branches?.length) {
        ends = step.branches.flatMap((lane,index) => {
          const id = branchKey(key,index)
          const label = t('oa.lane',{n:index+1})
          const subtitle = isFallback(step,lane) ? t('oa.fallback') :
            lane.priority == null ? '' : t('oa.priority') + ' ' + lane.priority
          nodes.push({ key:id, type:'LANE', name:label, parent:key, lane:index, subtitle })
          edges.push({sourceNodeId:key,targetNodeId:id})
          return visit(lane.nodes,[id])
        })
      }
    }
    return ends
  }
  visit(tree,[])
  return { nodes,edges }
}

// 有序树和服务端脱敏投影共用拓扑分层。每个汇合点必须位于最长前序分支之后。
// 只计算 LogicFlow 节点位置，线条、箭头、交互和视口变换均由库管理。
export function graphLayout(graph:Diagram) {
  const indexed = new Map(graph.nodes.map(node=>[node.key,{
    node,parents:[] as string[],children:[] as string[],left:0,width:1,rank:0,
  }]))
  const edges = graph.edges.filter(edge => indexed.has(edge.sourceNodeId) && indexed.has(edge.targetNodeId))
  for (const {sourceNodeId,targetNodeId} of edges) {
    indexed.get(targetNodeId)!.parents.push(sourceNodeId)
    indexed.get(sourceNodeId)!.children.push(targetNodeId)
  }
  const ordered = [...indexed.values()].filter(n=>!n.parents.length)
  const remaining = new Map([...indexed].map(([key,n])=>[key,n.parents.length]))
  for (const here of ordered) {
    for (const target of here.children) {
      const next = indexed.get(target)!
      next.rank = Math.max(next.rank,here.rank+1)
      const count = remaining.get(target)!-1
      remaining.set(target,count)
      if (!count) ordered.push(next)
    }
  }
  if (ordered.length !== indexed.size) return {nodes:[],edges:[]}
  for (const node of [...ordered].reverse()) {
    node.width = Math.max(1,node.children.reduce((sum,key)=>{
      const child = indexed.get(key)!
      return sum + (child.parents.length === 1 ? child.width : 1)
    },0))
  }
  for (const node of ordered) {
    if (node.parents.length > 1) {
      const parents = node.parents.map(key=>indexed.get(key)!)
      node.left = Math.min(...parents.map(p=>p.left))
      node.width = Math.max(node.width,...parents.map(p=>p.left+p.width-node.left))
    }
    let offset = node.left
    for (const key of node.children) {
      const child = indexed.get(key)!
      child.left = offset
      if (node.children.length === 1) child.width = Math.max(child.width,node.width)
      offset += child.width
    }
  }
  const nodes = ordered.map(({node,rank,left,width})=>({
    id:node.key, type:'approval-step', x:Math.round(246*(left+width/2)), y:68+rank*128, properties:{...node},
  }))
  return {nodes,edges:edges.map(edge=>({ ...edge,type:'curved-edge' }))}
}
