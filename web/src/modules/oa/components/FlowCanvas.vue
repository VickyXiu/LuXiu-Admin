<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { h, onBeforeUnmount, onMounted, ref, render, watch } from 'vue'
import { useResizeObserver } from '@vueuse/core'
import { FocusIcon as Aim, FullscreenIcon as FullScreen, ZoomInIcon as ZoomIn, ZoomOutIcon as ZoomOut } from 'tdesign-icons-vue-next'
import LogicFlow, { HtmlNode, HtmlNodeModel } from '@logicflow/core'
import curvedEdge from '@logicflow/extension/es/materials/curved-edge'
import '@logicflow/core/es/index.css'
import { t } from '../../configuration/composables/messageStore'
import StepCard from './StepCard.vue'
import { graphLayout, stepSize, type Card, type Diagram } from '../model/graph'

const props = defineProps<{ graph: Diagram; current?:string; interactive?:boolean }>()
const emit = defineEmits<{ select:[card:Card] }>()
const surface = ref<HTMLElement>()
const host = ref<HTMLElement>()
let engine:LogicFlow | undefined
let viewport: 'fit' | 'center' | 'manual' = 'fit'
let positions:ReturnType<typeof graphLayout>['nodes'] = []
let topology = ''
let previous = new Map<string,string>()

class StepModel extends HtmlNodeModel {
  setAttributes() {
    this.width = stepSize.width
    this.height = stepSize.height
  }
  getDefaultAnchor() {
    return [
      { x: this.x, y: this.y - this.height/2, id: this.id+'-in' },
      { x: this.x, y: this.y + this.height/2, id: this.id+'-out' },
    ]
  }
}
class StepView extends HtmlNode {
  setHtml(root: SVGForeignObjectElement) {
    const { card, selected, interactive } = this.props.model.properties as { card: Card; selected:boolean; interactive:boolean }
    render(h(StepCard,{card,active:selected,interactive,onChoose:()=>emit('select',card)}),root)
  }
  componentWillUnmount() {
    if (this.rootEl) render(null,this.rootEl)
    super.componentWillUnmount()
  }
}
function center() {
  viewport = 'center'
  const current = props.graph.nodes.find(card=>card.status==='CURRENT')
  const node = positions.find(item=>item.id===props.current) ??
    positions.find(item=>item.id===current?.key) ?? positions[0]
  if (!engine || !node || !host.value) return
  engine.zoom(1)
  engine.focusOn({x:node.x, y:Math.max(node.y,host.value.clientHeight/2)})
}
function zoom(inward:boolean) {
  viewport = 'manual'
  engine?.zoom(inward)
}
function fit(reveal = false) {
  if (!engine || !positions.length) return
  viewport = 'fit'
  engine.fitView(20,20)
  // 切到手机单栏时让仍有焦点的画布留在视口内，编辑表单时不抢滚动位置。
  const canvas = surface.value
  if (canvas && (reveal || canvas.contains(document.activeElement))) {
    canvas.scrollIntoView({block:'nearest',inline:'nearest'})
  }
}
function sync() {
  if (!engine) return
  // 名称、状态和选中项变化只更新卡片，不重新排版或重置手动缩放。
  const next = JSON.stringify([props.graph.nodes.map(card=>card.key),props.graph.edges])
  const values = new Map<string,string>()
  const properties = (card:Card)=>{
    const data = {card:{...card},selected:card.key===props.current,interactive:!!props.interactive}
    values.set(card.key,JSON.stringify(data))
    return data
  }
  if (topology !== next) {
    const {nodes,edges} = graphLayout(props.graph)
    positions = nodes
    const items = nodes.map(node=>({...node,properties:properties(node.properties)}))
    engine.render({ nodes:items, edges:edges.map(edge=>({...edge,
      sourceAnchorId:edge.sourceNodeId+'-out',targetAnchorId:edge.targetNodeId+'-in',
    })) })
    topology = next
    if (viewport === 'fit') fit()
    else if (viewport === 'center') center()
  } else if (positions.length) {
    for (const card of props.graph.nodes) {
      const data = properties(card)
      if (previous.get(card.key)!==values.get(card.key)) engine.setProperties(card.key,data)
    }
  }
  previous = values
}
function resize() {
  const root = host.value
  if (!root?.clientWidth || !root.clientHeight) return
  if (!engine) {
    engine = new LogicFlow({
      container:root, isSilentMode:true, stopMoveGraph:false, stopScrollGraph:true, stopZoomGraph:true,
      history:false, keyboard:{enabled:false}, grid:false, snapline:false,
    })
    // 多路并行在手机上可能需要缩到 20% 以下，否则 fitView 会直接放弃缩放。
    engine.setZoomMiniSize(0.005)
    engine.register({type:'approval-step',view:StepView,model:StepModel})
    engine.register(curvedEdge)
    engine.setTheme({
      html:{stroke:'transparent',fill:'transparent',strokeWidth:0},
      polyline:{stroke:'var(--td-text-color-placeholder)',strokeWidth:1.5},
      arrow:{offset:6,verticalLength:4},
    })
    sync()
  } else {
    engine.resize(root.clientWidth,root.clientHeight)
    // 弹窗展开和工具栏换行会触发后续尺寸变化，保留用户选择的视图。
    if (viewport === 'fit') fit()
    else if (viewport === 'center') center()
  }
}
useResizeObserver(host,resize)
onMounted(resize)
watch([() => props.graph,() => props.current,() => props.interactive], sync, {deep:true,flush:'post'})
onBeforeUnmount(() => {
  engine?.destroy()
  engine=undefined
})
defineExpose({center})
</script>
<template>
  <section ref="surface" class="flow-surface relative flex h-full min-w-0 flex-col overflow-hidden rounded-xl" :aria-label="t('oa.graph')">
    <div class="diagram-tools flex flex-wrap justify-center gap-1 p-2">
      <t-button theme="default" variant="outline" @click="zoom(false)"><template #icon><ZoomOut /></template>{{ t('oa.zoomOut') }}</t-button>
      <t-button theme="default" variant="outline" @click="zoom(true)"><template #icon><ZoomIn /></template>{{ t('oa.zoomIn') }}</t-button>
      <t-button theme="default" variant="outline" @click="center"><template #icon><Aim /></template>{{ t('oa.center') }}</t-button>
      <t-button theme="default" variant="outline" @click="fit(true)"><template #icon><FullScreen /></template>{{ t('oa.fit') }}</t-button>
    </div>
    <div ref="host" class="lf-host relative min-h-0 w-full min-w-0 flex-1 overflow-hidden" />
    <p v-if="!graph.nodes.length">{{ t('oa.noGraph') }}</p>
  </section>
</template>
<style scoped>
.flow-surface { container-type:inline-size; border:1px solid var(--td-component-stroke); background-color:var(--td-bg-color-secondarycontainer) }
.diagram-tools { background:var(--td-bg-color-container);
  border-bottom:1px solid var(--td-component-stroke); z-index:1 }
.diagram-tools .t-button { margin:0; height:auto; min-height:var(--td-comp-size-m); padding:4px 8px }
@container (max-width: 375px) {
  .diagram-tools { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); padding:8px }
  .diagram-tools .t-button { white-space:normal; overflow-wrap:anywhere; padding-inline:4px }
}
.lf-host {
  background:radial-gradient(var(--td-component-border) 1px, transparent 1px) 0 0/18px 18px }
.lf-host :deep(.lf-graph),.lf-host :deep(.lf-canvas-overlay) { background:transparent }
.lf-host :deep(.lf-node foreignObject) { pointer-events:all }
.lf-host :deep(.lf-canvas-overlay) { touch-action:none }
.flow-surface p { position:absolute; inset:50% 0 auto; text-align:center; color:var(--td-text-color-secondary) }
</style>
