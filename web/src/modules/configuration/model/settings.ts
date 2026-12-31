import { initialChoice, initialStatus, type DictOption } from '../../tenancy/composables/sessionStore'
import type { FormField } from '../../../components/formRules'
import type { Row } from '../../../utils/apiClient'
import type { Parameter } from '../../../types/v1.generated'
import { binaryOptions, dictionaryChoices, t } from '../composables/messageStore'
import type { Language } from '../composables/activeLanguagesStore'

// 仅映射内置参数分组的展示名称，租户自定义分组保留原文。
const parameterGroupKeys: Record<string, string> = {
  auth: 'operations.cache.category.session', security: 'messages.category.SECURITY', captcha: 'operations.cache.category.captcha',
  branding: 'site.settings', site: 'navigation.systemConfiguration', web: 'notice.link', tenant: 'space.tenant', org: 'organization.departments.title',
  localization: 'translation.settings', dict: 'configuration.dictionaries.title', watermark: 'space.watermark', region: 'regions.group',
  notice: 'messages.category.NOTICE', notification: 'notificationRules.title', mail: 'wave.EMAIL', oa: 'menu.oa',
  file: 'wave.files', excel: 'imports.excel', pagination: 'table.capacity', print: 'oa.template', report: 'menus.report',
  codegen: 'devtools.codegen.title', log_archive: 'operations.task.log_archive',
}
export function parameterGroupLabel(value?: string | null) {
  const code = value?.trim()
  if (!code) return '—'
  return Object.hasOwn(parameterGroupKeys, code) ? t(parameterGroupKeys[code]) : code
}

export const resources = {
  languages: { title: 'localization.system.title', fields: 'code name isoCode urlCode direction dateFormat timeFormat weekStart grouping decimalPoint thousandsSep active isDefault',
    columns: 'name code direction dateFormat timeFormat active isDefault publishedVersion builtIn', filters: 'keyword active' },
  'lang-texts': { title: 'settings.translations', fields: 'entityName entityId fieldName langCode content',
    columns: 'content entityName fieldName langCode', filters: 'keyword entityName fieldName langCode' },
  parameters: { title: 'settings.parameters', fields: 'code name groupCode valueType isTenantOverridable isSecret defaultValue description',
    columns: 'name code groupCode valueType defaultValue builtInValue source isTenantOverridable isSecret builtIn description', filters: 'keyword groupCode' },
  'storage-configs': { title: 'storage.title', fields: 'code name provider basePath endpoint bucket region pathStyle accessKey secretKey isDefault status remark',
    columns: 'name code provider basePath endpoint bucket hasCredentials isDefault status', filters: 'keyword provider status' },
  files: { title: 'settings.files', fields: 'bizType',
    columns: 'originalName sizeBytes contentType ownerUserId orgId visibility bizType sha256 createdAt', filters: 'keyword bizType orgId ownerUserId' },
} as const
export type Resource = keyof typeof resources
const labels: Record<string, string> = {
  ownerUserId:'wave.ownerUserId', orgId:'wave.orgId', visibility:'wave.visibility', source:'common.source', builtInValue:'wave.builtInValue', publishedVersion:'localization.publishedVersion', keyword: 'space.search', code: 'common.code', name: 'common.name', direction: 'localization.direction',
  active: 'localization.enableLanguage', builtIn: 'menus.builtIn', fieldName: 'settings.fieldName',
  langCode: 'localization.languageCode', content: 'localization.translatedText', defaultValue: 'operations.defaultValue',
  effectiveValue: 'parameters.effective', value: 'parameters.effective', provider: 'storage.provider',
  pathStyle: 'storage.pathStyle', endpoint: 'storage.endpoint', bucket: 'storage.bucket', region: 'storage.region', accessKey: 'storage.accessKey',
  secretKey: 'storage.secretKey', isDefault: 'storage.setDefault', hasCredentials: 'storage.keyState',
  status: 'common.status', remark: 'positions.remark', sizeBytes: 'files.fileSize', originalName: 'files.name',
  createdAt: 'files.uploadedAt', contentType: 'files.type', sha256: 'settings.hash',
}
export const labelKey = (key: string) => labels[key] ?? 'settings.' + key
type Dictionaries = Record<string, DictOption[]>
const remote = ['pathStyle', 'endpoint', 'region', 'accessKey', 'secretKey']
const switches = ['pathStyle', 'active', 'isTenantOverridable', 'isSecret', 'isDefault']

export function initialForm(resource: Resource, row?: Row, dicts: Dictionaries = {}): Row {
  const selected = (code: string) => dicts[code]?.find(item => item.isDefault === true && Number(item.status) !== 2)?.value
  const result: Row = {}
  if (!row) {
    for (const key of keys(resource, result)) {
      if (switches.includes(key)) result[key] = initialChoice(key === 'active' ? dicts.common_status : dicts.yes_no, true, false)
      else if (key === 'provider') result.provider = selected('storage_provider')
      else if (key === 'status') result.status = initialStatus(dicts.common_status)
      else if (key === 'direction') result.direction = selected('language_direction')
      else if (key === 'valueType') result.valueType = selected('parameter_value_type')
    }
  }
  if (row) for (const key of resources[resource].fields.split(' ')) {
    if (['accessKey','secretKey'].includes(key) || (row.isSecret && ['defaultValue','value'].includes(key))) continue
    result[key] = row[key === 'value' ? 'effectiveValue' : key]
  }
  if (row?.valueType === 'BOOLEAN' && !row.isSecret) {
    const key = resource === 'parameters' ? 'defaultValue' : 'value'
    result[key] = result[key]?.toLowerCase()
  }
  // 失效的选项不回显内部原码，也不替用户选择替代值。
  if (resource === 'parameters' && row?.allowedValues?.length && !row.allowedValues.includes(result.defaultValue))
    result.defaultValue = undefined
  return result
}

export function parameterValueLabel(row: Parameter, value: unknown, dicts?: Dictionaries) {
  const raw = String(value ?? '')
  if (!raw.trim()) return '—'
  if (row.allowedValues?.length) {
    const label = row.optionLabels?.[raw]?.trim()
    return label && label !== raw ? label : '—'
  }
  if (row.valueType === 'BOOLEAN') {
    const code = raw.toLowerCase()
    if (code !== 'true' && code !== 'false') return '—'
    return binaryOptions(dicts?.yes_no, 'true', 'false').find(item => item.value === code)?.label
      || t(code === 'true' ? 'parameters.on' : 'parameters.off')
  }
  return raw
}

export function reminderDays(input: string) {
  const values = input.split(/[,，]/).map(s => s.trim())
  if (!values.every(v => /^\d+$/.test(v) && +v >= 1 && +v <= 36500)) return []
  return [...new Set(values.map(Number))].sort((a,b) => b-a)
}

function validateValue(type: string, input: unknown, row?:Row) {
  const invalid = t('parameters.selectValid')
  if (row?.code === 'region.amap_key' && typeof input === 'string' && (input.length > 128 || /[\s\p{Cc}]/u.test(input))) return t('regions.keyFormat')
  const value = String(input ?? '').trim()
  if (row?.allowedValues?.length && !row.allowedValues.includes(value)) return invalid
  if (row?.minValue != null || row?.maxValue != null) {
    if (!/^-?\d+$/.test(value) || Number(value) < (row.minValue ?? -Infinity) || Number(value) > (row.maxValue ?? Infinity)) return invalid
  }
  if (row?.code === 'tenant.expiry_reminder_days' && (!reminderDays(value).length || value.includes('，'))) return invalid
  if (['file.allowed_extensions','file.blocked_extensions'].includes(row?.code) && value &&
      (value.length > 1000 || !value.split(',').every(v => /^\.?[a-zA-Z0-9_-]+$/.test(v.trim())))) return invalid
  if (type === 'NUMBER' && !Number.isFinite(Number(input))) return invalid
  if (type === 'BOOLEAN' && !/^(true|false)$/i.test(String(input))) return invalid
  if (type === 'JSON') {
    try { JSON.parse(String(input)) } catch { return invalid }
  }
  return ''
}

export function options(key: string, languages: Language[] = [], dicts: Dictionaries = {}): FormField['options'] {
  switch (key) {
    case 'provider': return (dicts.storage_provider ?? []).map(({ value, label }) => ({ value, label }))
    case 'direction': return dictionaryChoices(dicts.language_direction)
    case 'langCode': return languages.map(row => ({ value: row.code, label: row.name + ' (' + row.code + ')' }))
    case 'valueType': return dictionaryChoices(dicts.parameter_value_type)
    case 'status': return dictionaryChoices(dicts.common_status).map(item => ({
      value:Number(item.value), label:item.label,
    }))
    case 'active': return binaryOptions(dicts.common_status, true, false)
  }
}

function keys(resource: Resource, model: Row) {
  return resources[resource].fields.split(' ').filter(key => model.provider !== 'LOCAL' || !remote.includes(key))
}
export function formFields(resource: Resource, model: Row, row?: Row, languages?: Language[], dicts?: Dictionaries): FormField[] {
  return keys(resource, model).map(key => {
    const field: FormField = { key, label: t(labelKey(key)), required: ['code','name','provider','bucket','endpoint','status',
      'groupCode','valueType','direction','weekStart','fieldName','langCode','entityName','entityId','content'].includes(key) }
    if (resource === 'languages' && key === 'isDefault') field.label = t('localization.default')
    const choices = options(key, languages, dicts)
    if (switches.includes(key)) {
      const flags = key === 'active' ? dicts?.common_status : dicts?.yes_no
      Object.assign(field, { kind: 'select', required: true, options: binaryOptions(flags, true, false) })
    } else if (choices) Object.assign(field, { kind: 'select', options: choices })
    if (row) field.disabled = ['code','valueType','isSecret'].includes(key) || (row.builtIn && key === 'isTenantOverridable')
    if (key === 'weekStart') Object.assign(field, { kind: 'integer', min: 0, max: 6 })
    if (key === 'code') field.max = resource === 'languages' ? 32 : 64
    if (key === 'code' && resource === 'languages') {
      field.validate = value => /^[a-zA-Z]{2,8}(-[a-zA-Z0-9]{1,8})*$/.test(String(value)) ? '' : t('error.LANGUAGE_INVALID')
    }
    if (key === 'name') field.max = 100
    if (key === 'entityName') field.placeholder = t('translation.customName')
    if (key === 'fieldName') field.placeholder = t('translation.customField')
    if (key === 'entityId') {
      field.placeholder = t('translation.customId')
      field.validate = value => /^[1-9]\d*$/.test(String(value)) ? '' : t('error.FIELD_FORMAT_INVALID', { field: field.label })
    }
    if (['content','description','remark'].includes(key)) Object.assign(field, { kind: 'textarea', max: key === 'content' ? undefined : 500 })
    if (key === 'bizType') field.max = 64
    if (['value','defaultValue'].includes(key)) {
      const type = row?.valueType ?? model.valueType
      const secret = row?.isSecret ?? model.isSecret
      field.kind = secret ? 'password' : type === 'JSON' ? 'textarea' : 'text'
      field.required = !secret && (type !== 'STRING' || row?.code === 'site.title' || row?.code === 'tenant.expiry_reminder_days' || !!row?.allowedValues?.length)
      if (row?.code === 'site.title') field.max = 16000
      if (row?.minValue != null || row?.maxValue != null) field.help = t('settings.parameterRange', {min:row.minValue ?? '−∞',max:row.maxValue ?? '∞'})
      field.validate = value => validateValue(type, value, row)
      if (secret && row) field.placeholder = t('space.keep')
      if (row?.code === 'region.amap_key') {
        field.max = 128
        field.help = t('regions.keyFormat')
      }
      if (!secret && row?.allowedValues?.length) {
        field.kind = 'select'
        field.options = row.allowedValues.map((value: string) => {
          const label = parameterValueLabel(row, value)
          return { value, label, disabled: label === '—' }
        })
      } else if (!secret && type === 'BOOLEAN') {
        field.kind = 'select'
        field.options = binaryOptions(dicts?.yes_no, 'true', 'false')
      }
    }
    if (key === 'accessKey' || key === 'secretKey') {
      field.kind = 'password'
      if (row) field.placeholder = t('storage.keepKey')
    }
    if (key === 'active' && (row?.isDefault || model.isDefault)) field.disabled = true
    if (key === 'status' && model.isDefault) field.disabled = true
    if (key === 'isDefault') field.disabled = row?.isDefault === true || (resource === 'storage-configs' && model.status !== 1) || (resource === 'languages' && !model.active)
    if (field.disabled) field.required = false
    if (key === 'bucket') {
      field.required = model.provider !== 'LOCAL'
      field.max = 128
      field.validate = value => (model.provider === 'LOCAL' ? /(^[\\/]|^[a-z]:|\.\.)/i : /[\\/]|\.\./).test(String(value)) ? t('storage.invalidPath') : ''
    }
    if (key === 'basePath') field.validate = value => /(^[\\/]|^[a-z]:|\.\.)/i.test(String(value)) ? t('storage.invalidPath') : ''
    if (key === 'endpoint') field.validate = value => {
      try {
        const url = new URL(String(value))
        if ((url.protocol === 'https:' || (url.protocol === 'http:' && ['localhost','127.0.0.1'].includes(url.hostname))) &&
            !url.username && !url.password && !url.search && !url.hash && url.pathname === '/') return ''
      } catch { /* invalid URL */ }
      return t('storage.invalidEndpoint')
    }
    return field
  })
}

// 仅提交当前可见的写入字段。掩码、只读元数据及切换到本地存储前的密钥不会进入请求。
export function inputBody(resource: Resource, model: Row, row?: Row) {
  const result: Row = row ? { version: row.version } : {}
  if (resource === 'storage-configs' && model.provider === 'LOCAL') result.pathStyle = model.pathStyle
  for (const key of keys(resource, model)) {
    const value = model[key]
    const secret = ['accessKey','secretKey'].includes(key) ||
      (['value','defaultValue'].includes(key) && (row?.isSecret ?? model.isSecret))
    if (secret && (!value?.trim() || value === '******')) continue
    result[key] = typeof value === 'string' && !secret ? value.trim() : value
  }
  return result
}
