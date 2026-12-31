<script setup lang="ts">
import { CheckIcon, CloseIcon } from 'tdesign-icons-vue-next'
import { PageDialog } from './PageOverlays'
import { Alert as TAlert, Button as TButton } from 'tdesign-vue-next'
import SchemaForm from './SchemaForm.vue'
import { fieldRule, type FormField } from './formRules'
import type { Rule } from '@form-create/tdesign'
import { t } from '../modules/configuration/composables/localeStore'
import { computed, h, ref, useId, useSlots, watch, type Component } from 'vue'
import { useUnsavedForm } from '../hooks/useUnsavedForm'
import { ApiError, displayError } from '../utils/apiClient'
export type { FormField } from './formRules'

const props = withDefaults(defineProps<{
  open: boolean
  title: string
  fields: FormField[]
  pending?: boolean
  extraDirty?: boolean
  error?: string | Error
  readonly?: boolean
  width?: string
  columns?: 1 | 2
  closeOnClickModal?: boolean
  confirmDisabled?: boolean
  confirmLabel?: string
  confirmIcon?: Component
}>(), { closeOnClickModal: true })
const value = defineModel<Record<string, any>>({ required: true })
const emit = defineEmits<{ close: []; submit: [] }>()
const formId = useId()
const form = ref<InstanceType<typeof SchemaForm>>()
const slots = useSlots()
const hasLayout = computed(() => props.fields.some(field => field.span !== undefined))
const paired = computed(() => props.columns === 2 && !hasLayout.value)
const dialogWidth = computed(() => props.width ?? (hasLayout.value ? 'min(760px, 95vw)' : paired.value ? '720px' : '540px'))
const visibleFields = computed(() => props.readonly
  ? props.fields.map(field => ({ ...field, disabled: true, required: false })) : props.fields)
const initial = ref('')
watch(() => props.open, (open) => {
  if (open) {
    initial.value = JSON.stringify(value.value)
  }
}, { immediate: true })
const canClose = useUnsavedForm(
  () => props.open && !props.readonly && (!!props.extraDirty || JSON.stringify(value.value) !== initial.value),
  () => props.open && !!props.pending,
)
const serverField = computed(() => {
  const path = props.error instanceof ApiError ? props.error.body.details?.fieldPath : undefined
  const field = typeof path === 'string' ? path.split(/[.\[]/, 1)[0] : undefined
  return props.fields.some((item) => item.key === field) ? field : undefined
})
const serverMessage = computed(() => displayError(props.error ?? ''))

const rules = computed<Rule[]>(() => [
  { type:'before', cache:false },
  ...visibleFields.value.map((field,index) => {
    const rule = fieldRule(field, formId + '-' + index, paired.value)
    if (slots['field-' + field.key]) rule.cache = false
    if (serverField.value === field.key) {
      rule.wrap = { ...rule.wrap, status:'error', showErrorMessage:false,
        tips:() => h('small', { class:'field-error', role:'alert' }, serverMessage.value) }
    }
    return rule
  }),
  { type:'after', cache:false },
])
watch(() => props.error, error => { if (error && props.open) void form.value?.revealError() }, { flush:'post' })

/** 关闭表单前等待保存结束，存在未提交的修改时由用户确认。 */
async function close() {
  if (await canClose()) emit('close')
}

/** 避免等待服务端响应期间通过回车重复提交。 */
let validating = false
async function submit() {
  if (validating || props.readonly || props.pending || props.confirmDisabled) return
  validating = true
  try {
    if (await form.value?.validate() && props.open && !props.pending && !props.confirmDisabled && !props.readonly) emit('submit')
  } finally {
    validating = false
  }
}
</script>

<template>
  <PageDialog :model-value="open" :title="title" :width="dialogWidth" :close-on-click-modal="closeOnClickModal" :before-close="close">
    <SchemaForm ref="form" :id="formId" :values="value" :rules="rules" class="form-grid"
      :class="{ paired, 'schema-grid': !paired }" :disabled="pending || readonly"
      @change="(key, next) => value[key] = next" @submit="submit">
      <template #type-before><slot name="before-fields" /></template>
      <template v-for="name in Object.keys(slots).filter(key => key.startsWith('field-'))" #[name]>
        <slot :name="name" />
      </template>
      <template #type-after>
        <slot name="after-fields" />
        <Transition name="form-feedback">
          <t-alert v-if="serverMessage && !serverField" class="form-request-error full-line" theme="error">{{ serverMessage }}</t-alert>
        </Transition>
      </template>
    </SchemaForm>
    <template #footer>
      <t-button variant="outline" theme="default" :disabled="pending" @click="close"><template #icon><CloseIcon /></template>{{ t(readonly ? 'common.close' : 'common.cancel') }}</t-button>
      <t-button v-if="!readonly" theme="primary" type="submit" :form="formId" :disabled="confirmDisabled" :loading="pending">
        <template #icon><component :is="confirmIcon ?? CheckIcon" /></template>
        {{ confirmLabel || t('form.confirm') }}</t-button>
    </template>
  </PageDialog>
</template>

<style scoped>
@media (min-width: 700px) {
  .form-grid.paired { grid-template-columns: repeat(2, minmax(0,1fr)); }
  .form-grid.paired > :deep(.field-label:nth-child(odd):not(:has(~ .field-label))) { grid-column: 1 / -1; }
}
.form-create.form-grid.t-form > :deep(.field-label.t-form__item) { margin:0; min-width:0 }
.form-grid :deep(.field-label .t-form__label--top) { padding:0; min-height:0; line-height:1.5; white-space:normal }
.form-grid :deep(.field-label .t-form__label > label) { display:inline; overflow-wrap:anywhere }
.form-grid :deep(.field-label .t-form__controls) { min-width:0 }
.form-grid :deep(.field-error) { color:var(--lx-danger) }
.form-grid:has(.t-input__extra, .field-error, .form-request-error) { padding-block-end:8px }
</style>
