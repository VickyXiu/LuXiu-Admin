<script setup lang="ts">
import { computed } from 'vue'
import { ElCollapseTransition, ElButton, ElForm, ElMessage, ElMessageBox, ElOption, ElTag } from 'element-plus'
import { ArrowDown, ArrowUp, Delete } from '@element-plus/icons-vue'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import OfflineIcon from '../menu/OfflineIcon.vue'
import { t } from '../localization/messages'
import type { BuilderField } from '../devtools/formSchema'
import { findStep, insertTypes, isGateway, makeNode, walk, type Step } from './flow'
import { branchKey, type Diagram } from './graph'
import StepSettings from './StepSettings.vue'
import BranchSettings from './BranchSettings.vue'

const props = defineProps<{ tree:Step[]; fields:BuilderField[]; graph:Diagram; readonly:boolean; current:string; definitionId?:string; custom?:boolean }>()
const emit = defineEmits<{ select:[key:string] }>()
const card = computed(() => props.graph.nodes.find(c=>c.key===props.current))
const spot = computed(() => findStep(props.tree,card.value?.parent ?? props.current))
const step = computed(() => spot.value?.step)
const lane = computed(() => card.value?.lane)
const movable = computed(() => lane.value==null && !!step.value && !['START','END'].includes(step.value.type))
const canAdd = computed(() => !props.readonly && !!spot.value)
const glyph = { APPROVAL:'ri:user-follow-line', CC:'ri:mail-send-line', CONDITION:'ri:git-branch-line', PARALLEL:'ri:git-fork-line',
  INCLUSIVE:'ri:git-merge-line', SUB_PROCESS:'ri:node-tree' }
function selectLane(index?:number) {
  if (step.value) emit('select',index == null ? step.value.key : branchKey(step.value.key,index))
}
function insert(type:typeof insertTypes[number]) {
  const here = spot.value
  if (!canAdd.value || !here) return
  const depth = here.depth + Number(lane.value!=null)
  if ([...walk(props.tree)].length>=150 || depth>6 || depth>=6 && ['PARALLEL','CONDITION','INCLUSIVE'].includes(type)) {
    ElMessage.warning(t('oa.stepLimit'))
    return
  }
  const node = makeNode(type,props.tree)
  if (lane.value != null) here.step.branches![lane.value].nodes.push(node)
  else here.siblings.splice(here.index + Number(here.step.type!=='END'),0,node)
  emit('select',node.key)
}
function mayMove(delta:number) {
  const here = spot.value
  const target = here?.siblings[here.index+delta]
  return movable.value && !!target && target.type !== 'START' && target.type !== 'END'
}
function move(delta:number) {
  const here = spot.value
  if (props.readonly || !here || !mayMove(delta)) return
  here.siblings.splice(here.index,1)
  here.siblings.splice(here.index+delta,0,here.step)
}
async function remove() {
  const here = spot.value
  if (!movable.value || props.readonly || !here) return
  try {
    await ElMessageBox.confirm(t('oa.removeNode',{name:here.step.name || t('oa.node.'+here.step.type)}),t('form.confirm'),{type:'warning'})
  } catch { return }
  here.siblings.splice(here.index,1)
  if (here.siblings.length) emit('select',here.siblings[Math.max(0,here.index-1)].key)
  else if (here.parent && here.lane) emit('select',branchKey(here.parent.key,here.parent.branches!.indexOf(here.lane)))
}
</script>
<template>
  <div class="step-editor">
    <AdaptiveSelect :model-value="current" filterable :aria-label="t('oa.stepList')" @update:model-value="emit('select',$event)">
      <el-option v-for="node in graph.nodes" :key="node.key" :value="node.key"
        :label="node.parent ? [findStep(tree,node.parent)?.step.name,node.name].filter(Boolean).join(' · ') :
          [t('oa.node.'+node.type),node.name].filter((text,i,all)=>text && all.indexOf(text)===i).join(' · ')" />
    </AdaptiveSelect>
    <template v-if="step">
      <div class="step-header">
        <el-tag>{{ t('oa.node.'+step.type) }}</el-tag>
        <div v-if="movable && !readonly" class="step-changes">
          <el-button :icon="ArrowUp" text :disabled="!mayMove(-1)" @click="move(-1)">{{ t('common.moveUp') }}</el-button>
          <el-button :icon="ArrowDown" text :disabled="!mayMove(1)" @click="move(1)">{{ t('common.moveDown') }}</el-button>
          <el-button :icon="Delete" text type="danger" @click="remove">{{ t('common.delete') }}</el-button>
        </div>
      </div>
      <el-collapse-transition>
        <div v-if="canAdd" class="insert">
          <strong>{{ lane != null ? t('oa.addToLane') : t(step.type==='END' ? 'oa.addStepBefore' : 'oa.addStepAfter',
            {name:step.name || t('oa.node.'+step.type)}) }}</strong>
          <el-button v-for="type in insertTypes" :key="type" :data-insert="type" @click="insert(type)">
            <template #icon><OfflineIcon :name="glyph[type]" /></template>{{ t('oa.node.'+type) }}
          </el-button>
        </div>
      </el-collapse-transition>
      <el-form v-if="lane==null" :key="current" :disabled="readonly" label-position="top" @submit.prevent>
        <StepSettings :step="step" :tree="tree" :fields="fields" :readonly="readonly" :custom="custom" :definition-id="definitionId" />
      </el-form>
      <BranchSettings v-if="isGateway(step)" :key="current" :step="step" :fields="fields"
        :readonly="readonly" :index="lane" @select="selectLane" />
    </template>
    <p v-else>{{ t('oa.pickStep') }}</p>
  </div>
</template>
<style scoped>
.step-header { display:flex; gap:4px; align-items:center; flex-wrap:wrap; margin:12px 0 }
.step-changes { display:flex; flex-wrap:wrap; align-items:center; gap:4px; margin-inline-start:auto }
.step-header .el-button { margin:0; padding-inline:5px }
.insert { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); padding:10px; background:var(--el-fill-color-lighter); border-radius:10px; gap:6px; margin-bottom:14px }
.insert strong { grid-column:1/-1; font-size:13px; font-weight:500; line-height:1.5; overflow-wrap:anywhere }
.insert .el-button { white-space:normal; height:auto; min-height:var(--el-component-size); padding:7px 4px; line-height:1.3; margin:0 }
.insert :deep(.el-button span) { overflow-wrap:anywhere }
</style>
