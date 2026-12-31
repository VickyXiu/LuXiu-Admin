import type { OaStartForm, OaSelection } from '../../../types/v1.generated'
import { parseFields, type BuilderField } from '../../devtools/model/formSchema'
import { t } from '../../configuration/composables/messageStore'

export type ApprovalForm = Pick<OaStartForm, 'fieldPermissions' | 'fields' | 'selections'>
export type Values = Record<string, unknown>
export type Selections = Record<string, string[]>
export type Field = BuilderField & { editable: boolean }

export const validId = (id: unknown): id is string => typeof id === 'string' && /^[1-9]\d{0,18}$/.test(id) && BigInt(id) <= 9223372036854775807n
export const validIds = (ids?: string[] | null) => !!ids?.length && ids.length <= 100 && ids.every(validId) && new Set(ids).size === ids.length
export const required = (label: string) => t('form.required', { label })

export function approvalFields(form: ApprovalForm): Field[] {
  const permissions = form.fieldPermissions
  return parseFields(JSON.stringify(form.fields ?? [])).flatMap(field => {
    const mode = permissions?.[field.key]
    if (mode !== 'EDIT' && mode !== 'READONLY') return []
    return [{ ...field, ...(field.kind === 'integer' && { precision: 0 }), editable: mode === 'EDIT' && !field.disabled }]
  })
}

export const empty = (value: unknown) => value == null || (typeof value === 'string' && !value.trim()) || (Array.isArray(value) && !value.length)

export function acceptsApprovalValue(field: Field, value: unknown) {
  if (value == null) return true
  switch (field.kind) {
    case 'integer': return typeof value === 'number' && Number.isSafeInteger(value) &&
      (field.min == null || value >= field.min) && (field.max == null || value <= field.max)
    case 'date': {
      if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith('0000')) return false
      const date = new Date(value)
      return !Number.isNaN(date.getTime()) && date.toISOString().slice(0, 10) === value
    }
    case 'switch': return typeof value === 'boolean'
    case 'user': return empty(value) || (field.multiple ? Array.isArray(value) && validIds(value) : validId(value))
    case 'select': {
      const choice = (item: unknown) => field.options?.some(option => !option.disabled && option.value === item)
      return field.multiple ? Array.isArray(value) && value.every(choice) && new Set(value).size === value.length : choice(value)
    }
    default: return typeof value === 'string' && value.length <= Math.min(32768, field.max ?? 32768)
  }
}

/** 使用已有业务校验结果驱动 TDesign 表单项，避免延迟提交或在切换节点时重置字段。 */
export function fieldFeedback(message?:string) {
  return message ? { status: 'error' as const, tips: message } : {}
}

export function displayField(field: Field, value: unknown): string {
  if (empty(value)) return '—'
  if (Array.isArray(value)) return value.map(item => displayField(field, item)).join(' / ')
  if (field.kind === 'select') {
    const label = field.options?.find(option => option.value === value)?.label?.trim()
    return label && !/^\d{15,}$/.test(label) ? label : '—'
  }
  if (field.kind === 'user') return '—' // 用户关联由 UserField 按权限查询显示名。
  return typeof value === 'boolean' ? t(value ? 'common.yes' : 'common.no') : String(value)
}

// 再次发起使用最新发布的表单，不能把上一个版本隐藏或失效的字段带入新申请。
export function copyForStart(form: ApprovalForm, previous: Values) {
  return Object.fromEntries(approvalFields(form).filter(field => field.editable && Object.hasOwn(previous, field.key) &&
    acceptsApprovalValue(field, previous[field.key])).map(({ key }) => [key, previous[key]]))
}

export function selectable(form: ApprovalForm) {
  return (form.selections ?? []).filter((item): item is OaSelection & { nodeKey: string } =>
    !!item.nodeKey && !(item.nodeKey in Object.prototype))
}

export function prepareForm(form: ApprovalForm, values: Values, selected: Selections = {}) {
  const errors: Record<string, string> = {}
  const data: Values = {}
  for (const field of approvalFields(form)) {
    if (!field.editable) continue
    const { key } = field
    const value = values[key]
    if (field.required && empty(value)) errors[key] = required(field.label)
    else if (!acceptsApprovalValue(field, value)) errors[key] = t('error.OA_FIELD_INVALID')
    if (Object.hasOwn(values, key)) data[key] = value ?? null
  }
  const selections: Selections = {}
  const selectionErrors: Record<string, string> = {}
  for (const item of selectable(form)) {
    if (!validIds(selected[item.nodeKey])) selectionErrors[item.nodeKey] = required(item.name || t('oa.assignee'))
    else selections[item.nodeKey] = selected[item.nodeKey]
  }
  return { data, selections, errors, selectionErrors, valid: !Object.keys(errors).length && !Object.keys(selectionErrors).length }
}
