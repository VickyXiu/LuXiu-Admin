import type { BaseNodeModel } from '@logicflow/core'
import { Dagre } from '@logicflow/layout/lib/dagre'
import { t } from '../../configuration/composables/messageStore'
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

export const stepSize = {width:208,height:86}

export function graphLayout(graph:Diagram) {
  const cards = new Map(graph.nodes.map(card=>[card.key,card]))
  if (!cards.size) return {nodes:[],edges:[]}
  const edges = graph.edges.filter(edge=>cards.has(edge.sourceNodeId) && cards.has(edge.targetNodeId))
  // longest-path 以终点为基准。反向建图再自下而上排版，让长短不一的分支从同一行开始。
  const dagre = new Dagre()
  dagre.option = {rankdir:'BT',ranker:'longest-path',nodesep:40,ranksep:44,marginx:20,marginy:24}
  const reversed = edges.map(({sourceNodeId,targetNodeId},index)=>({
    id:String(index), sourceNodeId:targetNodeId, targetNodeId:sourceNodeId,
  }))
  // 在 LogicFlow 首次渲染前排版，Dagre 仅读取节点模型的 id 和尺寸。
  const boxes = [...cards.keys()].map(id=>({id,...stepSize}))
  const layout = dagre.runDagreLayout(boxes as BaseNodeModel[],reversed,new Map())
  // Dagre 会为环路自动反转边，审批流不能显示与原始方向相反的流程。
  if (edges.some(edge=>layout.node(edge.sourceNodeId).y >= layout.node(edge.targetNodeId).y)) {
    return {nodes:[],edges:[]}
  }
  const nodes = [...cards.values()].map(card=>{
    const {x,y} = layout.node(card.key)
    return {id:card.key,type:'approval-step',x,y,properties:{...card}}
  })
  const links = edges.map(edge=>{
    const from = layout.node(edge.sourceNodeId), to = layout.node(edge.targetNodeId)
    // 保留 Dagre 绕开跨层节点的途经点，将两端接回卡片的底部和顶部中心锚点。
    const route = layout.edge(edge.targetNodeId,edge.sourceNodeId).points.slice(1,-1).reverse()
    const pointsList = [
      {x:from.x,y:from.y+stepSize.height/2}, {x:from.x,y:route[0].y},
      ...route,
      {x:to.x,y:route[route.length-1].y}, {x:to.x,y:to.y-stepSize.height/2},
    ]
    return {...edge,type:'curved-edge',pointsList}
  })
  return {nodes,edges:links}
}
