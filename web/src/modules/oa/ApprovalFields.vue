<script setup lang="ts">
import { FormItem as TFormItem } from 'tdesign-vue-next'
import { computed } from 'vue'
import BinaryChoice from '../../components/BinaryChoice.vue'
import DynamicFormControl from '../../components/DynamicFormControl.vue'
import { fieldColumn } from '../../components/formGrid'
import { t } from '../localization/messages'
import { fieldFeedback, approvalFields, displayField, empty, prepareForm, selectable, type ApprovalForm, type Selections, type Values } from './formModel'
import OaPicker from './OaPicker.vue'
import UserField from './UserField.vue'

const props = defineProps<{
  form: ApprovalForm
  values: Values
  selections: Selections
  submitted: boolean
  disabled?: boolean
  readonly?: boolean
  custom?: boolean
  documentMode?: boolean
}>()
const fields = computed(() => approvalFields(props.form))
const validation = computed(() => props.submitted ? prepareForm(props.form, props.values, props.selections) : undefined)
</script>
<template>
  <slot name="heading" :count="fields.length" :editable="!readonly && fields.some(field => field.editable)" />
  <p v-if="!fields.length && !custom" class="muted">{{ t('oa.noFields') }}</p>
  <div v-if="fields.length" class="schema-grid approval-fields min-w-0" :class="{ 'document-fields': documentMode }">
    <t-form-item v-for="field in fields" :key="field.key" :label="field.label" class="oa-field schema-cell min-w-0 wrap-anywhere"
      :style="fieldColumn(field)" :class="{ 'empty-value': empty(values[field.key]) }"
      :required-mark="!readonly && field.editable && field.required" v-bind="fieldFeedback(validation?.errors[field.key])">
      <UserField v-if="field.kind === 'user'" v-model="values[field.key]" :field="field"
        :readonly="readonly || !field.editable" :disabled="disabled" />
      <span v-else-if="readonly || !field.editable" class="read-value">{{ displayField(field, values[field.key]) }}</span>
      <BinaryChoice v-else-if="field.kind === 'switch'" code="yes_no" :model-value="values[field.key] as boolean | undefined"
        :disabled="disabled" :aria-label="field.label" :aria-required="field.required" @update:model-value="values[field.key] = $event" />
      <DynamicFormControl v-else v-model="values[field.key]" :field="field" :pending="disabled" />
      <small v-if="field.help && !readonly">{{ field.help }}</small>
    </t-form-item>
  </div>
  <template v-if="!readonly">
    <t-form-item v-for="item in selectable(form)" :key="item.nodeKey" class="oa-field approver-pick"
      :label="[item.name, t(item.type === 'CC' ? 'oa.pickCc' : 'oa.pickApprover')].join(' · ')" required-mark
      v-bind="fieldFeedback(validation?.selectionErrors[item.nodeKey])">
      <OaPicker :model-value="selections[item.nodeKey]" :label="item.name || t('oa.assignee')"
        :kind="item.type === 'CC' ? 'CC' : 'APPROVER'" multiple :disabled="disabled"
        @update:model-value="selections[item.nodeKey] = Array.isArray($event) ? $event : []" />
    </t-form-item>
  </template>
</template>
<style scoped>
.approval-fields { margin-bottom:var(--gap); align-items:start }
.approval-fields .oa-field { margin:0 }
.oa-field :deep(.t-form__controls-content) { min-width:0; flex-wrap:wrap; align-content:flex-start }
.oa-field :deep(.t-radio-group) { gap:4px 12px; max-width:100% }
.oa-field :deep(.t-radio) { margin-inline:0; max-width:100% }
.oa-field :deep(.t-radio__label) { white-space:normal; overflow-wrap:anywhere; padding-inline-start:4px }
@container schema-cell (max-width: 42px) {
  .oa-field :deep(.t-radio) { flex-direction:column; height:auto; width:100%; gap:4px }
  .oa-field :deep(.t-radio__label) { padding-inline:0 }
}
.oa-field :deep(.read-value) { min-width:0; max-width:100%; color:var(--ink); white-space:pre-wrap; line-height:1.55 }
.empty-value :deep(.read-value) { color:var(--quiet) }
.document-fields {
  --schema-column-gap:0;
  --schema-row-gap:0;
  margin:0;
  align-items:stretch;
  background:var(--panel);
}
.document-fields .oa-field { box-shadow:0 0 0 1px var(--hair); background:var(--panel) }
.document-fields :deep(.t-form__label) {
  display:flex;
  width:100%;
  margin:0;
  padding:8px min(12px, 5cqi);
  background:var(--sub);
  color:var(--muted);
  font-weight:500;
  line-height:1.5;
  font-size:12px;
  border-bottom:1px solid var(--hair);
}
.document-fields :deep(.t-form__controls-content) { padding:8px min(12px, 5cqi); line-height:1.55; font-size:14px }
.document-fields ~ .approver-pick { margin:var(--gap) }
.document-fields ~ .approver-pick + .approver-pick { margin-top:0 }
.oa-field :deep(.t-form__label) { white-space:pre-wrap; overflow-wrap:anywhere; max-width:100%; height:auto }
.oa-field :deep(.t-input-number), .oa-field :deep(.t-date-picker) { width:100% }
.oa-field :deep(.t-form-item-tips), .oa-field :deep(.t-input__extra) {
  position:static; width:100%; line-height:1.45; white-space:normal; overflow:visible; overflow-wrap:anywhere;
}
.document-fields :deep(.t-form-item-tips), .document-fields :deep(.t-form__controls > .t-input__extra) {
  padding:0 min(12px, 5cqi) 8px;
}
.oa-field small, .muted { color:var(--td-text-color-secondary); width:100%; overflow-wrap:anywhere }
</style>
