<script setup lang="ts">
import { computed, h, onBeforeUnmount, onMounted, ref, render, watch } from 'vue'
import { useResizeObserver } from '@vueuse/core'
import { ElButton } from 'element-plus'
import { Aim, FullScreen, ZoomIn, ZoomOut } from '@element-plus/icons-vue'
import LogicFlow, { HtmlNode, HtmlNodeModel } from '@logicflow/core'
import curvedEdge from '@logicflow/extension/es/materials/curved-edge'
import '@logicflow/core/es/index.css'
import { t } from '../localization/messages'
import StepCard from './StepCard.vue'
import { graphLayout, type Card, type Diagram } from './graph'

const props = defineProps<{ graph: Diagram; current?:string; interactive?:boolean }>()
const emit = defineEmits<{ select:[card:Card] }>()
const surface = ref<HTMLElement>()
const host = ref<HTMLElement>()
let engine:LogicFlow | undefined
let fitted = false
const positions = computed(() => graphLayout(props.graph))
let topology = ''
let previous = new Map<string,string>()

class StepModel extends HtmlNodeModel {
  setAttributes() {
    this.width = 208
    this.height = 86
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
  fitted = false
  const node = positions.value.nodes.find(item => item.id === props.current) ??
    positions.value.nodes.find(item => item.properties.status === 'CURRENT') ?? positions.value.nodes[0]
  if (!engine || !node || !host.value) return
  engine.zoom(1)
  engine.focusOn({x:node.x, y:Math.max(node.y,host.value.clientHeight/2)})
}
function zoom(inward:boolean) {
  fitted = false
  engine?.zoom(inward)
}
function fit(reveal = false) {
  if (!engine || !positions.value.nodes.length) return
  fitted = true
  engine.fitView(18,18)
  // 切到手机单栏时让仍有焦点的画布留在视口内，编辑表单时不抢滚动位置。
  const canvas = surface.value
  if (canvas && (reveal || canvas.contains(document.activeElement))) {
    canvas.scrollIntoView({block:'nearest',inline:'nearest'})
  }
}
function sync() {
  if (!engine) return
  const {nodes,edges} = positions.value
  const next = JSON.stringify([nodes.map(({id,x,y})=>[id,x,y]),edges])
  const values = new Map<string,string>()
  const items = nodes.map(node=>{
    const properties = { card:node.properties, selected:node.id===props.current, interactive:!!props.interactive }
    values.set(node.id,JSON.stringify(properties))
    return { ...node,properties }
  })
  if (topology !== next) {
    engine.render({ nodes:items, edges:edges.map(edge=>({...edge,
      sourceAnchorId:edge.sourceNodeId+'-out',targetAnchorId:edge.targetNodeId+'-in',
    })) })
    topology = next
    center()
  } else {
    for (const item of items) {
      if (previous.get(item.id)!==values.get(item.id)) engine.setProperties(item.id,item.properties)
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
    engine.register({type:'approval-step',view:StepView,model:StepModel})
    engine.register(curvedEdge)
    engine.setTheme({
      html:{stroke:'transparent',fill:'transparent',strokeWidth:0},
      polyline:{stroke:'var(--el-text-color-placeholder)',strokeWidth:1.5},
      arrow:{offset:6,verticalLength:4},
    })
    sync()
  } else {
    engine.resize(root.clientWidth,root.clientHeight)
    // 弹窗展开和工具栏换行会触发后续尺寸变化，保留用户选择的视图。
    if (fitted) fit()
    else center()
  }
}
useResizeObserver(host,resize)
onMounted(resize)
watch([positions,() => props.current,() => props.interactive], sync, {flush:'post'})
onBeforeUnmount(() => {
  engine?.destroy()
  engine=undefined
})
defineExpose({center})
</script>
<template>
  <section ref="surface" class="flow-surface" :aria-label="t('oa.graph')">
    <div class="diagram-tools">
      <el-button :icon="ZoomOut" @click="zoom(false)">{{ t('oa.zoomOut') }}</el-button>
      <el-button :icon="ZoomIn" @click="zoom(true)">{{ t('oa.zoomIn') }}</el-button>
      <el-button :icon="Aim" @click="center">{{ t('oa.center') }}</el-button>
      <el-button :icon="FullScreen" @click="fit(true)">{{ t('oa.fit') }}</el-button>
    </div>
    <div ref="host" class="lf-host" />
    <p v-if="!graph.nodes.length">{{ t('oa.noGraph') }}</p>
  </section>
</template>
<style scoped>
.flow-surface { position:relative; min-width:0; display:flex; flex-direction:column; height:100%; overflow:hidden;
  border:1px solid var(--el-border-color-light); border-radius:12px; background-color:var(--el-fill-color-lighter) }
.diagram-tools { display:flex; flex-wrap:wrap; justify-content:center; padding:8px; gap:5px; background:var(--el-bg-color);
  border-bottom:1px solid var(--el-border-color-lighter); z-index:1 }
.diagram-tools .el-button { margin:0; height:auto; min-height:30px; padding:5px 8px }
.flow-surface { container-type:inline-size }
@container (max-width: 375px) {
  .diagram-tools { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); padding:6px }
  .diagram-tools .el-button { white-space:normal; overflow-wrap:anywhere; padding-inline:4px }
}
.lf-host { position:relative; min-height:0; min-width:0; flex:1; width:100%; overflow:hidden;
  background:radial-gradient(var(--el-border-color) 1px, transparent 1px) 0 0/18px 18px }
.lf-host :deep(.lf-graph),.lf-host :deep(.lf-canvas-overlay) { background:transparent }
.lf-host :deep(.lf-node foreignObject) { pointer-events:all }
.lf-host :deep(.lf-canvas-overlay) { touch-action:none }
.flow-surface p { position:absolute; inset:50% 0 auto; text-align:center; color:var(--el-text-color-secondary) }
</style>
