<script setup lang="ts">
import { computed } from 'vue'
import { ElFormItem, ElRadio, ElRadioGroup } from 'element-plus'
import DynamicFormControl from '../../components/DynamicFormControl.vue'
import { fieldColumn } from '../../components/formGrid'
import { t } from '../localization/messages'
import { approvalFields, displayField, empty, prepareForm, selectable, type ApprovalForm, type Selections, type Values } from './formModel'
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
  <div v-if="fields.length" class="schema-grid approval-fields" :class="{ 'document-fields': documentMode }">
    <el-form-item v-for="field in fields" :key="field.key" :label="field.label" class="oa-field schema-cell"
      :style="fieldColumn(field)" :class="{ 'empty-value': empty(values[field.key]) }"
      :required="!readonly && field.editable && field.required" :error="validation?.errors[field.key]">
      <UserField v-if="field.kind === 'user'" v-model="values[field.key]" :field="field"
        :readonly="readonly || !field.editable" :disabled="disabled" />
      <span v-else-if="readonly || !field.editable" class="read-value">{{ displayField(field, values[field.key]) }}</span>
      <el-radio-group v-else-if="field.kind === 'switch'" :model-value="values[field.key] as boolean | undefined"
        :disabled="disabled" :aria-label="field.label" @update:model-value="values[field.key] = $event">
        <el-radio :value="true">{{ t('common.yes') }}</el-radio>
        <el-radio :value="false">{{ t('common.no') }}</el-radio>
      </el-radio-group>
      <DynamicFormControl v-else v-model="values[field.key]" :field="field" :pending="disabled" />
      <small v-if="field.help && !readonly">{{ field.help }}</small>
    </el-form-item>
  </div>
  <template v-if="!readonly">
    <el-form-item v-for="item in selectable(form)" :key="item.nodeKey" class="oa-field approver-pick"
      :label="[item.name, t(item.type === 'CC' ? 'oa.pickCc' : 'oa.pickApprover')].join(' · ')" required
      :error="validation?.selectionErrors[item.nodeKey]">
      <OaPicker :model-value="selections[item.nodeKey]" :label="item.name || t('oa.assignee')"
        :kind="item.type === 'CC' ? 'CC' : 'APPROVER'" multiple :disabled="disabled"
        @update:model-value="selections[item.nodeKey] = Array.isArray($event) ? $event : []" />
    </el-form-item>
  </template>
</template>
<style scoped>
.approval-fields { margin-bottom:var(--gap); align-items:start }
.oa-field { min-width:0 }
.approval-fields .oa-field { margin:0 }
.oa-field :deep(.el-form-item__content) { align-content:flex-start }
.oa-field :deep(.el-radio-group) { gap:4px 10px; max-width:100% }
.oa-field :deep(.el-radio) { margin-inline:0; max-width:100% }
.oa-field :deep(.el-radio__label) { white-space:normal; overflow-wrap:anywhere; padding-inline-start:4px }
@container schema-cell (max-width: 42px) {
  .oa-field :deep(.el-radio) { flex-direction:column; height:auto; width:100%; gap:2px }
  .oa-field :deep(.el-radio__label) { padding-inline:0 }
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
.document-fields :deep(.el-form-item__label) {
  display:flex;
  width:100%;
  margin:0;
  padding:6px min(12px, 5cqi);
  background:var(--sub);
  color:var(--muted);
  font-weight:500;
  line-height:1.5;
  font-size:12px;
  border-bottom:1px solid var(--hair);
}
.document-fields :deep(.el-form-item__content) { padding:9px min(12px, 5cqi); line-height:1.55; font-size:14px }
.document-fields ~ .approver-pick { margin:var(--gap) }
.document-fields ~ .approver-pick + .approver-pick { margin-top:0 }
.oa-field :deep(.el-form-item__label) { white-space:pre-wrap; overflow-wrap:anywhere; max-width:100%; height:auto }
.oa-field :deep(.el-input-number), .oa-field :deep(.el-date-editor) { width:100% }
.oa-field :deep(.el-form-item__error) { position:static; width:100%; line-height:1.45 }
.oa-field small, .muted { color:var(--el-text-color-secondary); width:100%; overflow-wrap:anywhere }
</style>
