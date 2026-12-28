<script setup lang="ts">
import { computed, ref } from 'vue'
import { ElCollapseTransition, ElButton, ElFormItem, ElInput, ElInputNumber, ElOption, ElRadioButton, ElRadioGroup } from 'element-plus'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { Check } from '@element-plus/icons-vue'
import type { BuilderField } from '../devtools/formSchema'
import { t } from '../localization/messages'
import { accessTypes, canEdit, modes, policies, readableFields, selectorTypes, usesFields, type Step } from './flow'
import { userSource } from './policies'
import PolicySettings from './PolicySettings.vue'
import SubProcessSettings from './SubProcessSettings.vue'
import OaPicker from './OaPicker.vue'
import ProtocolChoice from './ProtocolChoice.vue'

const props = defineProps<{ step:Step; tree:Step[]; fields:BuilderField[]; readonly:boolean; custom?:boolean; definitionId?:string }>()
const approver = computed(() => props.step.type === 'APPROVAL')
const selectors = computed(()=>selectorTypes.filter(value=>value!=='FORM_USER' || !props.custom))
const chainEnd = ref(props.step.selector?.untilRoleId ? 'ROLE' : props.step.selector?.untilPositionId ? 'POSITION' :
  props.step.selector?.levels != null ? 'LEVELS' : '')
function changeEnd(value:string) {
  if (chainEnd.value===value) return
  chainEnd.value=value
  props.step.selector={type:'MANAGER_CHAIN'}
}
const kind = computed(() => {
  const selector = props.step.selector?.type
  if (selector==='USER') return approver.value ? 'APPROVER' : 'CC'
  return selector==='POSITION' || selector==='ROLE' ? selector : undefined
})
function select(type:string) {
  if (props.step.selector?.type !== type) {
    chainEnd.value=''
    props.step.selector = type ? { type } : undefined
  }
}
function changeMode(mode:string) {
  props.step.mode = mode || undefined
  if (mode!=='RATIO') delete props.step.ratio
  if (mode!=='OR') {
    delete props.step.candidatePool
    if (props.step.allowedActions) props.step.allowedActions=props.step.allowedActions.filter(v=>v!=='CLAIM' && v!=='UNCLAIM')
  }
}
function permit(fields:BuilderField[], access:string) {
  const permissions = props.step.fieldPermissions ??= {}
  for (const field of fields) if (access!=='EDIT' || canEdit(props.step,field)) permissions[field.key] = access
}
</script>
<template>
  <el-form-item :label="t('oa.nodeName')" required>
    <el-input v-model="step.name" maxlength="100" :aria-label="t('oa.nodeName')" />
  </el-form-item>
  <template v-if="approver || step.type === 'CC'">
    <el-form-item :label="t('oa.assignees')" required>
      <ProtocolChoice :model-value="step.selector?.type" group="selector" :codes="selectors" :label="t('oa.assignees')" @update:model-value="select" />
    </el-form-item>
    <el-collapse-transition>
      <el-form-item v-if="step.selector && kind" required :label="t('oa.selector.' + step.selector.type)">
        <OaPicker :readonly="readonly" :key="kind" :kind="kind" :model-value="step.selector.ids" multiple
          :label="t('oa.selector.' + step.selector.type)" @update:model-value="step.selector!.ids = Array.isArray($event) ? $event : []" />
      </el-form-item>
    </el-collapse-transition>
    <el-collapse-transition>
      <el-form-item v-if="step.selector?.type==='FORM_USER'" required :label="t('oa.selector.FORM_USER')">
        <AdaptiveSelect v-model="step.selector.field" filterable clearable :aria-label="t('oa.selector.FORM_USER')">
          <el-option v-for="field in fields.filter(userSource)" :key="field.key" :value="field.key" :label="field.label+' · '+field.key" />
        </AdaptiveSelect>
      </el-form-item>
    </el-collapse-transition>
    <template v-if="step.selector?.type==='MANAGER_CHAIN'">
      <el-form-item required :label="t('oa.chainEnd')">
        <ProtocolChoice group="until" :codes="['LEVELS','ROLE','POSITION']" :model-value="chainEnd"
          :label="t('oa.chainEnd')" @update:model-value="changeEnd" />
      </el-form-item>
      <el-collapse-transition>
        <el-form-item v-if="chainEnd==='ROLE' || chainEnd==='POSITION'" required :label="t('oa.until.'+chainEnd)">
          <OaPicker :readonly="readonly" :key="chainEnd" :kind="chainEnd" :label="t('oa.until.'+chainEnd)"
            :model-value="chainEnd==='ROLE'?step.selector.untilRoleId:step.selector.untilPositionId"
            @update:model-value="step.selector![chainEnd==='ROLE'?'untilRoleId':'untilPositionId']=typeof $event==='string'?$event:undefined" />
        </el-form-item>
      </el-collapse-transition>
    </template>
    <el-collapse-transition>
      <el-form-item v-if="step.selector?.type==='MANAGER' || (step.selector?.type==='MANAGER_CHAIN' && chainEnd==='LEVELS')" required :label="t('oa.levels')">
        <el-input-number v-model="step.selector.levels" :min="1" :max="20" :precision="0" :aria-label="t('oa.levels')" />
      </el-form-item>
    </el-collapse-transition>
    <el-form-item :label="t('oa.emptyPolicy')" required>
      <ProtocolChoice :model-value="step.emptyPolicy" group="empty" :codes="policies" :label="t('oa.emptyPolicy')"
        @update:model-value="step.emptyPolicy=$event || undefined" />
    </el-form-item>
    <el-collapse-transition>
      <el-form-item v-if="approver" :label="t('oa.mode')" required>
        <ProtocolChoice :model-value="step.mode" group="mode" :codes="modes" :label="t('oa.mode')" @update:model-value="changeMode" />
      </el-form-item>
    </el-collapse-transition>
    <el-collapse-transition>
      <el-form-item v-if="step.mode==='RATIO'" :label="t('oa.ratio')" required>
        <el-input-number v-model="step.ratio" :min="1" :max="100" :precision="0" :aria-label="t('oa.ratio')" />
      </el-form-item>
    </el-collapse-transition>
  </template>
  <PolicySettings v-if="approver" :step="step" :readonly="readonly" />
  <SubProcessSettings v-if="step.type==='SUB_PROCESS' && step.subProcess" :link="step.subProcess"
    :definition-id="definitionId" :fields="readableFields(tree,fields)" :readonly="readonly" />
  <section v-if="usesFields(step) && !custom" class="field-access">
    <h4>{{ t('oa.access') }}</h4>
    <p v-if="!fields.length && !readonly">{{ t('oa.bindFirst') }}</p>
    <div v-if="!readonly && fields.length" class="bulk">
      <small>{{ t('oa.applyAll') }}</small>
      <el-button v-for="access in accessTypes.filter(value=>value!=='EDIT' || step.type!=='CC')" :key="access"
        :icon="Check" text bg @click="permit(fields,access)">{{ t('oa.access.'+access) }}</el-button>
    </div>
    <div v-for="field in fields" :key="field.key" class="access-row">
      <span>{{ field.label }} <small>{{ field.key }}</small></span>
      <el-radio-group :model-value="step.fieldPermissions?.[field.key]" :aria-label="field.label"
        @update:model-value="permit([field],String($event))">
        <el-radio-button v-for="access in accessTypes" :key="access" :value="access"
          :disabled="access==='EDIT' && !canEdit(step,field)">{{ t('oa.access.'+access) }}</el-radio-button>
      </el-radio-group>
    </div>
  </section>
</template>
<style scoped>
.field-access { margin-block:16px 8px; border-top:1px solid var(--el-border-color-lighter) }
h4 { font-size:14px; margin:14px 0 8px }
.bulk { display:flex; flex-wrap:wrap; gap:4px; align-items:center; padding-block:6px }
.bulk .el-button { margin:0; padding-inline:6px }
.access-row { display:grid; gap:6px; margin-top:12px; overflow-wrap:anywhere }
.access-row small, .bulk small { color:var(--el-text-color-secondary) }
.access-row :deep(.el-radio-button__inner) { padding-inline:9px }
</style>
