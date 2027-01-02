<script setup lang="ts">
import { Button as TButton, FormItem as TFormItem, Input as TInput, InputNumber as TInputNumber, Option as TOption, RadioButton as TRadioButton, RadioGroup as TRadioGroup } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed, ref } from 'vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { CheckIcon as Check } from 'tdesign-icons-vue-next'
import type { BuilderField } from '../../devtools/model/formSchema'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { dictionaryChoices, t } from '../../configuration/composables/messageStore'
import { canEdit, readableFields, usesFields, type Step } from '../model/flow'
import { userSource } from '../model/policies'
import PolicySettings from './PolicySettings.vue'
import SubProcessSettings from './SubProcessSettings.vue'
import OaPicker from './OaPicker.vue'
import ProtocolChoice from './ProtocolChoice.vue'

const props = defineProps<{ step:Step; tree:Step[]; fields:BuilderField[]; readonly:boolean; custom?:boolean; definitionId?:string }>()
const approver = computed(() => props.step.type === 'APPROVAL')
const session = useSessionStore()
const accessTypes = computed(() => dictionaryChoices(session.dicts.oa_field_access))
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
  <t-form-item :label="t('oa.nodeName')" required-mark>
    <t-input v-native-field v-model="step.name" :maxlength="100" :aria-label="t('oa.nodeName')" />
  </t-form-item>
  <template v-if="approver || step.type === 'CC'">
    <t-form-item :label="t('oa.assignees')" required-mark>
      <ProtocolChoice :model-value="step.selector?.type" code="oa_selector_type" :filter="value => !custom || value!=='FORM_USER'" :label="t('oa.assignees')" @update:model-value="select" />
    </t-form-item>
    <Transition name="form-feedback">
      <t-form-item v-if="step.selector && kind" required-mark :label="t('oa.selector.'+step.selector.type, {}, '—')">
        <OaPicker :readonly="readonly" :key="kind" :kind="kind" :model-value="step.selector.ids" multiple
          :label="t('oa.selector.'+step.selector.type, {}, '—')" @update:model-value="step.selector!.ids = Array.isArray($event) ? $event : []" />
      </t-form-item>
    </Transition>
    <Transition name="form-feedback">
      <t-form-item v-if="step.selector?.type==='FORM_USER'" required-mark :label="t('oa.selector.FORM_USER')">
        <AdaptiveSelect v-model="step.selector.field" filterable clearable :aria-label="t('oa.selector.FORM_USER')">
          <t-option v-for="field in fields.filter(userSource)" :key="field.key" :value="field.key" :label="field.label || '—'" />
        </AdaptiveSelect>
      </t-form-item>
    </Transition>
    <template v-if="step.selector?.type==='MANAGER_CHAIN'">
      <t-form-item required-mark :label="t('oa.chainEnd')">
        <ProtocolChoice code="oa_chain_end" :model-value="chainEnd"
          :label="t('oa.chainEnd')" @update:model-value="changeEnd" />
      </t-form-item>
      <Transition name="form-feedback">
        <t-form-item v-if="chainEnd==='ROLE' || chainEnd==='POSITION'" required-mark :label="t('oa.until.'+chainEnd, {}, '—')">
          <OaPicker :readonly="readonly" :key="chainEnd" :kind="chainEnd" :label="t('oa.until.'+chainEnd, {}, '—')"
            :model-value="chainEnd==='ROLE'?step.selector.untilRoleId:step.selector.untilPositionId"
            @update:model-value="step.selector![chainEnd==='ROLE'?'untilRoleId':'untilPositionId']=typeof $event==='string'?$event:undefined" />
        </t-form-item>
      </Transition>
    </template>
    <Transition name="form-feedback">
      <t-form-item v-if="step.selector?.type==='MANAGER' || (step.selector?.type==='MANAGER_CHAIN' && chainEnd==='LEVELS')" required-mark :label="t('oa.levels')">
        <t-input-number v-native-field :model-value="step.selector.levels ?? undefined" @update:model-value="step.selector!.levels=$event" :min="1" :max="20" :decimal-places="0" :aria-label="t('oa.levels')" />
      </t-form-item>
    </Transition>
    <t-form-item :label="t('oa.emptyPolicy')" required-mark>
      <ProtocolChoice :model-value="step.emptyPolicy" code="oa_empty_policy" :label="t('oa.emptyPolicy')"
        @update:model-value="step.emptyPolicy=$event || undefined" />
    </t-form-item>
    <Transition name="form-feedback">
      <t-form-item v-if="approver" :label="t('oa.mode')" required-mark>
        <ProtocolChoice :model-value="step.mode" code="oa_approval_mode" :label="t('oa.mode')" @update:model-value="changeMode" />
      </t-form-item>
    </Transition>
    <Transition name="form-feedback">
      <t-form-item v-if="step.mode==='RATIO'" :label="t('oa.ratio')" required-mark>
        <t-input-number v-native-field :model-value="step.ratio ?? undefined" @update:model-value="step.ratio=$event" :min="1" :max="100" :decimal-places="0" :aria-label="t('oa.ratio')" />
      </t-form-item>
    </Transition>
  </template>
  <PolicySettings v-if="approver" :step="step" :readonly="readonly" />
  <SubProcessSettings v-if="step.type==='SUB_PROCESS' && step.subProcess" :link="step.subProcess"
    :definition-id="definitionId" :fields="readableFields(tree,fields)" :readonly="readonly" />
  <section v-if="usesFields(step) && !custom" class="field-access mt-4 mb-2 min-w-0">
    <h4>{{ t('oa.access') }}</h4>
    <p v-if="!fields.length && !readonly">{{ t('oa.bindFirst') }}</p>
    <div v-if="!readonly && fields.length" class="bulk flex flex-wrap items-center gap-1 py-2">
      <small>{{ t('oa.applyAll') }}</small>
      <t-button theme="default" variant="text" v-for="{value:access,label} in accessTypes.filter(({value})=>value!=='EDIT' || step.type!=='CC')" :key="access" @click="permit(fields,access)"><template #icon><Check /></template>{{ label }}</t-button>
    </div>
    <div v-for="field in fields" :key="field.key" class="access-row mt-3 grid min-w-0 grid-cols-1 gap-2 wrap-anywhere">
      <span>{{ field.label || '—' }}</span>
      <t-radio-group theme="button" variant="default-filled" :model-value="step.fieldPermissions?.[field.key]" :aria-label="field.label"
        @update:model-value="permit([field],String($event))">
        <t-radio-button v-for="{value:access,label} in accessTypes" :key="access" :value="access"
          :disabled="access==='EDIT' && !canEdit(step,field)">{{ label }}</t-radio-button>
      </t-radio-group>
    </div>
  </section>
</template>
<style scoped>
.field-access { border-top:1px solid var(--td-component-stroke) }
h4 { font-size:var(--td-font-size-body-medium); margin:16px 0 8px }
.bulk .t-button { margin:0; padding-inline:8px }
.access-row small, .bulk small { color:var(--td-text-color-secondary) }
.access-row :deep(.t-radio-group--filled) {
  display:flex; flex-wrap:nowrap; align-items:stretch; min-width:0; width:100%; padding:4px; border-radius:12px;
}
.access-row :deep(.t-radio-group--filled .t-radio-button) {
  flex:1 1 0; min-width:0; height:auto; min-height:28px; padding:4px; border-radius:8px;
  justify-content:center; text-align:center; white-space:normal; overflow-wrap:anywhere; line-height:20px;
}
.access-row :deep(.t-radio-group__bg-block) { border-radius:8px }
</style>
