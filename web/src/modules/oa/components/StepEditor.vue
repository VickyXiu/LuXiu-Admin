<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Button as TButton, Form as TForm, Option as TOption, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { computed } from 'vue'
import { ArrowDownIcon as ArrowDown, ArrowUpIcon as ArrowUp, DeleteIcon as Delete } from 'tdesign-icons-vue-next'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import OfflineIcon from '../../../components/icons/OfflineIcon.vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { dictionaryChoices, t } from '../../configuration/composables/messageStore'
import type { BuilderField } from '../../devtools/model/formSchema'
import { findStep, insertTypes, isGateway, makeNode, walk, type Step } from '../model/flow'
import { branchKey, type Diagram } from '../model/graph'
import StepSettings from './StepSettings.vue'
import BranchSettings from './BranchSettings.vue'

const props = defineProps<{ tree:Step[]; fields:BuilderField[]; graph:Diagram; readonly:boolean; current:string; definitionId?:string; custom?:boolean }>()
const emit = defineEmits<{ select:[key:string] }>()
const session = useSessionStore()
const insertions = computed(() => dictionaryChoices(session.dicts.oa_node_type).flatMap(item => {
  const type = insertTypes.find(value => value === item.value)
  return type ? [{type, label:item.label}] : []
}))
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
    MessagePlugin.warning(t('oa.stepLimit'))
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
    await confirmAction(t('oa.removeNode',{name:here.step.name || t('oa.node.'+here.step.type, {}, '—')}),t('form.confirm'),t('form.confirm'))
  } catch { return }
  here.siblings.splice(here.index,1)
  if (here.siblings.length) emit('select',here.siblings[Math.max(0,here.index-1)].key)
  else if (here.parent && here.lane) emit('select',branchKey(here.parent.key,here.parent.branches!.indexOf(here.lane)))
}
</script>
<template>
  <div class="step-editor min-w-0">
    <AdaptiveSelect :model-value="current" filterable :aria-label="t('oa.stepList')" @update:model-value="emit('select',$event)">
      <t-option v-for="node in graph.nodes" :key="node.key" :value="node.key"
        :label="node.parent ? [readableOaName(node.parent,findStep(tree,node.parent)?.step.name),node.name].filter(Boolean).join(' · ') :
          [t('oa.node.'+node.type, {}, '—'),readableOaName(node.key,node.name)].filter((text,i,all)=>text && all.indexOf(text)===i).join(' · ')" />
    </AdaptiveSelect>
    <template v-if="step">
      <div class="step-header my-3 flex flex-wrap items-center gap-2">
        <t-tag variant="light-outline" theme="primary">{{ t('oa.node.'+step.type, {}, '—') }}</t-tag>
        <div v-if="movable && !readonly" class="step-changes ms-auto flex flex-wrap items-center gap-1">
          <t-button theme="default" variant="text" :disabled="!mayMove(-1)" @click="move(-1)"><template #icon><ArrowUp /></template>{{ t('common.moveUp') }}</t-button>
          <t-button theme="default" variant="text" :disabled="!mayMove(1)" @click="move(1)"><template #icon><ArrowDown /></template>{{ t('common.moveDown') }}</t-button>
          <t-button theme="danger" variant="text" @click="remove"><template #icon><Delete /></template>{{ t('common.delete') }}</t-button>
        </div>
      </div>
      <Transition name="form-feedback">
        <div v-if="canAdd" class="insert mb-4 grid grid-cols-2 gap-2 rounded-lg p-3">
          <strong>{{ lane != null ? t('oa.addToLane') : t(step.type==='END' ? 'oa.addStepBefore' : 'oa.addStepAfter',
            {name:step.name || t('oa.node.'+step.type, {}, '—')}) }}</strong>
          <t-button theme="default" variant="outline" v-for="{type,label} in insertions" :key="type" :data-insert="type" @click="insert(type)">
            <template #icon><OfflineIcon :name="glyph[type]" /></template>{{ label }}
          </t-button>
        </div>
      </Transition>
      <t-form v-if="lane==null" :key="current" :disabled="readonly" label-align="top">
        <StepSettings :step="step" :tree="tree" :fields="fields" :readonly="readonly" :custom="custom" :definition-id="definitionId" />
      </t-form>
      <BranchSettings v-if="isGateway(step)" :key="current" :step="step" :fields="fields"
        :readonly="readonly" :index="lane" @select="selectLane" />
    </template>
    <p v-else>{{ t('oa.pickStep') }}</p>
  </div>
</template>
<style scoped>
.step-header .t-button { margin:0; padding-inline:4px }
.insert { background:var(--td-bg-color-secondarycontainer) }
.insert strong { grid-column:1/-1; font-size:var(--td-font-size-body-small); font-weight:500; line-height:1.5; overflow-wrap:anywhere }
.insert .t-button { white-space:normal; height:auto; min-height:var(--td-comp-size-m); padding:8px 4px; line-height:1.3; margin:0 }
.insert :deep(.t-button span) { overflow-wrap:anywhere }
</style>
