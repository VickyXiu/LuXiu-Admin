<script setup lang="ts">
import { CheckIcon, CloseIcon } from 'tdesign-icons-vue-next'
import { PageDialog } from './PageOverlays'
import { Alert as TAlert, Button as TButton } from 'tdesign-vue-next'
import DynamicFormControl from './DynamicFormControl.vue'
import { fieldColumn } from './formGrid'
import { keepErrorVisible, revealInvalidField } from './nativeField'
/** 组件 --> 复用各管理页的逐项编辑表单和错误反馈。 */
import { t } from '../modules/localization/locale'
import { computed, nextTick, ref, useId, watch, type Component } from 'vue'
import { useUnsavedForm } from '../hooks/useUnsavedForm'
import { ApiError, displayError } from '../utils/apiClient'
export interface FormField {
  key: string
  label: string
  span?: number
  kind?: 'text' | 'integer' | 'select' | 'user' | 'switch' | 'url' | 'password' | 'textarea' | 'date' | 'datetime'
  options?: { label: string; value: any; disabled?: boolean }[]
  search?: (keyword: string) => void
  loading?: boolean
  multiple?: boolean
  clearable?: boolean
  disabled?: boolean
  required?: boolean
  placeholder?: string
  precision?: number
  min?: number
  max?: number
  help?: string
  validate?: (value: unknown) => string
}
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
const form = ref<HTMLFormElement>()
const hasLayout = computed(() => props.fields.some(field => field.span !== undefined))
const paired = computed(() => props.columns === 2 && !hasLayout.value)
const dialogWidth = computed(() => props.width ?? (hasLayout.value ? 'min(760px, 95vw)' : paired.value ? '720px' : '540px'))
const visibleFields = computed(() => props.readonly
  ? props.fields.map(field => ({ ...field, disabled: true, required: false })) : props.fields)
const initial = ref('')
const attempted = ref(false)
watch(() => props.open, (open) => {
  if (open) {
    initial.value = JSON.stringify(value.value)
    attempted.value = false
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

/**
 * 对普通字段和非原生选择组件使用一致的必填和范围检查。
 * @param field 当前表单的字段定义
 * @returns 当前字段不合法时可在输入附近展示的提示
 */
function validate(field: FormField) {
  if (field.disabled) return ''
  const input = value.value[field.key]
  const empty = input === undefined || input === null ||
    (typeof input === 'string' && !input.trim()) || (Array.isArray(input) && !input.length)
  if (empty) return field.required ? t('form.required',{label:field.label}) : ''
  if (field.kind === 'integer' && (!Number.isInteger(input) ||
      (field.min !== undefined && input < field.min) || (field.max !== undefined && input > field.max))) {
    return t('form.integer',{label:field.label})
  }
  return field.validate?.(input) ?? ''
}

/** 优先展示当前提交的字段错误，否则使用本地输入检查结果。 */
function fieldMessage(field: FormField) {
  return serverField.value === field.key ? serverMessage.value : attempted.value ? validate(field) : ''
}

async function revealError() {
  await nextTick()
  if (!props.open) return
  const error = form.value?.querySelector<HTMLElement>(':is(.field-error, .t-form-item-tips, .form-request-error):not(.form-feedback-leave-active)')
  revealInvalidField(error?.closest<HTMLElement>('.field-label') ?? error)
}
watch(() => props.error, error => { if (error) void revealError() })

/** 关闭表单前等待保存结束，存在未提交的修改时由用户确认。 */
async function close() {
  if (await canClose()) emit('close')
}

/** 避免等待服务端响应期间通过回车重复提交。 */
function submit() {
  if (props.readonly || props.pending || props.confirmDisabled) return
  attempted.value = true
  if (props.fields.some(field => validate(field))) void revealError()
  else emit('submit')
}
</script>

<template>
  <PageDialog :model-value="open" :title="title" :width="dialogWidth" :close-on-click-modal="closeOnClickModal" :before-close="close">
    <form ref="form" :id="formId" class="form-grid" :class="{ paired, 'schema-grid': !paired }" novalidate @submit.prevent="submit">
      <slot name="before-fields" />
      <TransitionGroup name="field-row">
        <component v-for="field in visibleFields" :key="field.key"
          :is="field.kind === 'switch' || $slots['field-' + field.key] ? 'div' : 'label'" class="field-label"
          :class="{ 'schema-cell': !paired }" :style="paired ? undefined : fieldColumn(field)">
          <span>{{ field.label }}<span class="required" v-if="field.required" aria-hidden="true"> *</span></span>
          <slot :name="'field-' + field.key">
            <DynamicFormControl v-model="value[field.key]" :field="field" :pending="pending" />
          </slot>
          <small v-if="field.help">{{ field.help }}</small>
          <Transition name="form-feedback" @after-enter="keepErrorVisible">
            <small v-if="fieldMessage(field)" class="field-error" role="alert">{{ fieldMessage(field) }}</small>
          </Transition>
        </component>
      </TransitionGroup>
      <slot name="after-fields" />
      <Transition name="form-feedback" @after-enter="keepErrorVisible">
        <t-alert v-if="serverMessage && !serverField" class="form-request-error full-line" theme="error">{{ serverMessage }}</t-alert>
      </Transition>
    </form>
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
  .form-grid.paired > .field-label:nth-child(odd):not(:has(~ .field-label)) { grid-column: 1 / -1; }
}
.field-error, .required { color: var(--lx-danger); }
.form-grid:has(.field-error, .form-request-error) { padding-block-end:8px }
</style>
