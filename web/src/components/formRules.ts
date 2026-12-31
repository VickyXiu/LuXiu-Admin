import type { Rule } from '@form-create/tdesign'
import { h } from 'vue'
import { t } from '../modules/configuration/composables/messageStore'
import { fieldColumn } from './formGrid'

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

/** 仅映射声明过的字段，接口和导入 JSON 均不作为可执行的 FormCreate 规则解析。 */
export function controlRule(field: FormField, id?: string): Rule {
  const props = {
    disabled: !!field.disabled, placeholder: field.placeholder,
    'aria-label': field.label, 'aria-required': !!field.required,
  }
  const directives = { nativeField: { value: id } }
  switch (field.kind) {
    case 'user':
      return { type:'user', props:{ field, id, disabled:field.disabled } }
    case 'select':
      return { type:'adaptiveSelect', props:{ ...props, id, filterable:true, options:field.options,
        loading:field.loading, remoteMethod:field.search, multiple:field.multiple, clearable:field.clearable,
        placeholder:field.placeholder || t('form.pick') } }
    case 'switch':
      return { type:'switch', props:{ ...props, role:'switch' } }
    case 'date':
    case 'datetime':
      return { type:'datePicker', directives, props:{ ...props, popupProps:{ overlayClassName:'form-date-options' },
        enableTimePicker:field.kind === 'datetime', valueType:field.kind === 'date' ? 'YYYY-MM-DD' : 'Date' } }
    case 'integer':
      return { type:'inputNumber', directives, props:{ ...props, min:field.min, max:field.max, decimalPlaces:field.precision } }
    case 'textarea':
      return { type:'textarea', directives, props:{ ...props, maxlength:field.max } }
    default:
      return { type:'input', directives, class:field.kind === 'url' ? 'private-url' : undefined,
        props:{ ...props, type:field.kind || 'text', maxlength:field.max, autocomplete:'off' } }
  }
}

export function fieldValidation(field: FormField): NonNullable<Rule['validate']> {
  if (field.disabled) return []
  const rules: NonNullable<Rule['validate']> = []
  if (field.required) {
    const message = t('form.required', { label:field.label })
    rules.push({ required:true, message }, { whitespace:true, message })
  }
  if (field.kind === 'integer') {
    const message = t('form.integer', { label:field.label })
    rules.push({ validator:(v:unknown) => v == null || v === '' || Number.isSafeInteger(v), message })
    if (field.min !== undefined) rules.push({ min:field.min, message })
    if (field.max !== undefined) rules.push({ max:field.max, message })
  }
  if (field.validate) rules.push({ validator:(value:unknown) => {
    if (value == null || typeof value === 'string' && !value.trim() || Array.isArray(value) && !value.length) return true
    const message = field.validate!(value)
    return message ? { result:false, message } : true
  } })
  return rules
}

/** TDesign 自身的 Row 默认为 12 栏。保留项目统一的 24 列 CSS Grid，由 FormCreate 管理每个 FormItem。 */
export function fieldRule(field: FormField, id?: string, paired = false): Rule {
  return {
    ...controlRule(field, id), field:field.key, title:field.label, validate:fieldValidation(field),
    wrap:{
      class:paired ? 'field-label' : 'field-label schema-cell',
      style:paired ? undefined : fieldColumn(field),
      for:field.kind === 'switch' ? undefined : id,
      requiredMark:!!field.required,
      help:field.help ? () => h('small', field.help) : undefined,
    },
  }
}
