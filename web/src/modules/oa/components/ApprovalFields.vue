<script setup lang="ts">
import type { Rule } from '@form-create/tdesign'
import { computed, ref, useId } from 'vue'
import BinaryChoice from '../../../components/BinaryChoice.vue'
import SchemaForm from '../../../components/SchemaForm.vue'
import { fieldRule } from '../../../components/formRules'
import { t } from '../../configuration/composables/messageStore'
import {
  acceptsApprovalValue, approvalFields, displayField, empty, required, selectable, validIds,
  type ApprovalForm, type Field, type Selections, type Values,
} from '../model/formModel'
import OaPicker from './OaPicker.vue'

const props = defineProps<{
  form: ApprovalForm
  values: Values
  selections: Selections
  disabled?: boolean
  readonly?: boolean
  custom?: boolean
  documentMode?: boolean
}>()
defineEmits<{ submit:[] }>()
const formId = useId()
const renderer = ref<InstanceType<typeof SchemaForm>>()
const fields = computed(() => approvalFields(props.form))
const picks = computed(() => props.readonly ? [] : selectable(props.form))
// Schema 字段名不能含 @。将选人字段隔离，避免与同名业务字段冲突。
const model = computed(() => Object.fromEntries([
  ...fields.value.map(({ key }) => [key, props.values[key]]),
  ...picks.value.map(({ nodeKey }) => ['@' + nodeKey, props.selections[nodeKey]]),
]))
function update(key:string, value:unknown) {
  if (props.readonly || props.disabled) return
  if (key.startsWith('@')) props.selections[key.slice(1)] = Array.isArray(value) ? value : []
  else if (fields.value.some(item => item.key === key && item.editable)) props.values[key] = value
}

function approvalRule(field:Field, index:number): Rule {
  const readonly = props.readonly || !field.editable
  const id = readonly ? undefined : formId + '-' + index
  const rule = fieldRule({ ...field, disabled:readonly, required:!readonly && field.required,
    help:props.readonly ? undefined : field.help }, id)
  rule.wrap = { ...rule.wrap, class:['oa-field schema-cell min-w-0 wrap-anywhere',
    { 'empty-value':readonly && empty(props.values[field.key]) }] }
  if (readonly || field.kind === 'user') {
    rule.type = field.kind === 'user' ? 'user' : 'read'
    rule.props = { field, readonly, id }
    delete rule.directives
  } else if (field.kind === 'switch') rule.type = 'decision'
  if (!readonly) rule.validate!.push({
    validator:(value:unknown) => acceptsApprovalValue(field, value), message:t('error.OA_FIELD_INVALID'),
  })
  return rule
}

const rules = computed<Rule[]>(() => {
  const result:Rule[] = [{ type:'heading', cache:false }]
  if (fields.value.length) result.push({
    type:'div', class:['schema-grid approval-fields min-w-0', { 'document-fields':props.documentMode }],
    children:fields.value.map(approvalRule),
  })
  for (const item of picks.value) {
    const label = item.name || t('oa.assignee')
    result.push({
      type:'candidate', field:'@' + item.nodeKey,
      title:[label, t(item.type === 'CC' ? 'oa.pickCc' : 'oa.pickApprover')].join(' · '),
      wrap:{ class:'oa-field approver-pick', requiredMark:true },
      props:{ label, kind:item.type === 'CC' ? 'CC' : 'APPROVER' },
      validate:[{ validator:validIds, message:required(label) }],
    })
  }
  result.push({ type:'footer', cache:false })
  return result
})
defineExpose({ validate:() => renderer.value?.validate() })
</script>

<template>
  <SchemaForm ref="renderer" class="approval-form" :rules="rules" :values="model" :disabled="disabled"
    @change="update" @submit="$emit('submit')">
    <template #type-heading>
      <slot name="heading" :count="fields.length" :editable="!readonly && fields.some(field => field.editable)" />
      <p v-if="!fields.length && !custom" class="muted">{{ t('oa.noFields') }}</p>
    </template>
    <template #type-read="{ rule, model:input }">
      <span class="read-value">{{ displayField(rule.props.field, input.value) }}</span>
    </template>
    <template #type-decision="{ rule, model:input }">
      <BinaryChoice code="yes_no" :model-value="input.value" :disabled="disabled"
        :aria-label="rule.title" :aria-required="rule.wrap.requiredMark" @update:model-value="input.callback" />
    </template>
    <template #type-candidate="{ rule, model:input }">
      <OaPicker :model-value="input.value" :label="rule.props.label" :kind="rule.props.kind" multiple
        :disabled="disabled" @update:model-value="input.callback" />
    </template>
    <template #type-footer><slot name="footer" /></template>
  </SchemaForm>
</template>
<style scoped>
:deep(.approval-fields) { align-items:start }
.approval-form.t-form.form-create :deep(.approval-fields .oa-field.t-form__item) { margin:0 }
:deep(.oa-field .t-form__controls-content) { min-width:0; flex-wrap:wrap; align-content:flex-start }
:deep(.oa-field .t-radio-group) { gap:4px 12px; max-width:100% }
:deep(.oa-field .t-radio) { margin-inline:0; max-width:100% }
:deep(.oa-field .t-radio__label) { white-space:normal; overflow-wrap:anywhere; padding-inline-start:4px }
@container schema-cell (max-width: 42px) {
  :deep(.oa-field .t-radio) { flex-direction:column; height:auto; width:100%; gap:4px }
  :deep(.oa-field .t-radio__label) { padding-inline:0 }
}
:deep(.oa-field .read-value) { min-width:0; max-width:100%; color:var(--ink); white-space:pre-wrap; line-height:1.55 }
:deep(.empty-value .read-value) { color:var(--quiet) }
:deep(.document-fields) {
  --field-space:28px; /* 20px 提示行与下边框之间保留 8px。 */
  --schema-column-gap:0;
  --schema-row-gap:0;
  margin:0;
  align-items:stretch;
  background:var(--panel);
}
:deep(.document-fields .oa-field) { box-shadow:0 0 0 1px var(--hair); background:var(--panel) }
:deep(.document-fields .t-form__label) {
  display:flex;
  width:100%;
  margin:0;
  padding:8px min(12px, 5cqi);
  background:var(--sub);
  color:var(--muted);
  font-weight:500;
  line-height:1.5;
  font-size:var(--td-font-size-body-small);
  border-bottom:1px solid var(--hair);
}
:deep(.document-fields .t-form__controls-content) { padding:8px min(12px, 5cqi); line-height:1.55; font-size:var(--td-font-size-body-medium) }
:deep(.document-fields ~ .approver-pick) { margin:var(--gap) }
:deep(.document-fields ~ .approver-pick + .approver-pick) { margin-top:0 }
:deep(.oa-field .t-form__label) { white-space:pre-wrap; overflow-wrap:anywhere; max-width:100%; height:auto }
:deep(.oa-field .t-input-number), :deep(.oa-field .t-date-picker) { width:100% }
/* 只读单据没有校验规则，不为静态值额外留空。 */
:deep(.document-fields .oa-field:not(.t-form__item-with-rules) > .t-form__controls) { padding-block-end:0 }
:deep(.document-fields .oa-field .t-form__controls > :is(.t-form-item-tips, .t-input__extra)) {
  padding:0 min(12px, 5cqi) 8px;
}
:deep(.oa-field small), .muted { color:var(--td-text-color-secondary); width:100%; overflow-wrap:anywhere }
</style>
