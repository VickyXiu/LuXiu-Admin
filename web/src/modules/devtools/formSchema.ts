import type { FormField } from '../../components/DynamicFormDialog.vue'
import { validSpan } from '../../components/formGrid'
import { t } from '../localization/messages'
import { fieldKinds, type FieldKind } from './fieldKinds'

interface Option { label: string; value: string | number | boolean; disabled?: boolean }
export interface BuilderField extends Omit<FormField, 'kind' | 'options' | 'validate' | 'search' | 'loading'> {
  kind: FieldKind
  options?: Option[]
}

export function nextKey(fields: BuilderField[], prefix: string) {
  const used = new Set(fields.map(field => field.key))
  let n = 1
  while (used.has(prefix + n)) n++
  return prefix + n
}

export function newOption(options: Option[]) {
  const used = new Set(options.map(item => String(item.value)))
  let n = 1
  while (used.has(String(n))) n++
  return { label: t('devtools.formBuilder.option', { n }), value: String(n) }
}

export function changeKind(field: BuilderField, kind: FieldKind) {
  if (field.kind === kind) return
  for (const key of ['options', 'multiple', 'clearable', 'min', 'max', 'precision'] as const) delete field[key]
  field.kind = kind
  if (kind === 'select') {
    const first = newOption([])
    field.options = [first, newOption([first])]
  }
  if (kind === 'integer') field.precision = 0
}

export function newField(fields: BuilderField[], kind: FieldKind): BuilderField {
  const field: BuilderField = { key: nextKey(fields, kind), kind: 'text', label: t(fieldKinds[kind]) }
  changeKind(field, kind)
  return field
}

export function exampleFields(): BuilderField[] {
  return [
    { key: 'name', kind: 'text', label: t('common.name'), required: true },
    { ...newField([], 'select'), key: 'category', label: t('common.category'), required: true },
    { key: 'start', kind: 'date', label: t('common.start') },
    { key: 'description', kind: 'textarea', label: t('common.description') },
  ]
}

const common = ['key', 'label', 'kind', 'required', 'placeholder', 'help', 'disabled', 'span']
const special: Record<FieldKind, string[]> = {
  text: ['max'], textarea: ['max'], integer: ['min', 'max', 'precision'],
  select: ['options', 'multiple', 'clearable'], user: ['multiple', 'clearable'], date: [], switch: [],
}
const object = (value: unknown): value is Record<string, unknown> =>
  !!value && typeof value === 'object' && !Array.isArray(value)
const nonempty = (value: unknown): value is string => typeof value === 'string' && !!value.trim()
const optionalBoolean = (value: unknown) => value === undefined || typeof value === 'boolean'

function validOptions(input: unknown) {
  if (!Array.isArray(input) || !input.length) return false
  const values = new Set<string>()
  for (const item of input) {
    if (!object(item) || !nonempty(item.label) || !optionalBoolean(item.disabled) ||
      Object.keys(item).some(k => !['label', 'value', 'disabled'].includes(k))) return false
    const value = item.value
    if (!(nonempty(value) || typeof value === 'boolean' || Number.isFinite(value)) || values.has(String(value))) return false
    values.add(String(value))
  }
  return true
}

// JSON 只接收静态 FormField 数据。未声明的属性、回调和保留对象键均不传给控件。
export function schemaError(fields: unknown) {
  if (!Array.isArray(fields)) return t('devtools.formBuilder.invalidJson')
  const keys = new Set<string>()
  for (const [index, field] of fields.entries()) {
    const n = index + 1
    if (!object(field)) return t('devtools.formBuilder.invalidField', { n })
    const { key, label, min, max, precision } = field
    if (typeof key !== 'string' || !/^[a-zA-Z_][a-zA-Z0-9_]*$/.test(key) || key in Object.prototype ||
      key === 'prototype' || key.startsWith('__v_') || keys.has(key)) return t('devtools.formBuilder.invalidKey', { n })
    keys.add(key)
    const kind = field.kind === undefined ? 'text' : field.kind
    if (!nonempty(label) || typeof kind !== 'string' || !Object.hasOwn(fieldKinds, kind) ||
      (Object.hasOwn(field, 'span') && !validSpan(field.span)) ||
      Object.keys(field).some(k => !common.includes(k) && !special[kind as FieldKind].includes(k)) ||
      ![field.disabled, field.required, field.multiple, field.clearable].every(optionalBoolean) ||
      [field.placeholder, field.help].some(value => value !== undefined && typeof value !== 'string')) {
      return t('devtools.formBuilder.invalidField', { n })
    }
    if ((min !== undefined && !Number.isSafeInteger(min)) || (max !== undefined && !Number.isSafeInteger(max)) ||
      (typeof max === 'number' && (typeof min === 'number' && min > max || kind !== 'integer' && max < 0)) ||
      (precision !== undefined && precision !== 0)) return t('devtools.formBuilder.invalidRange', { n })
    if (kind === 'select' && !validOptions(field.options)) return t('devtools.formBuilder.invalidOptions', { n })
  }
  return ''
}

export function parseFields(source: string): BuilderField[] {
  let data: unknown
  try { data = JSON.parse(source) }
  catch { throw new Error(t('devtools.formBuilder.invalidJson')) }
  const error = schemaError(data)
  if (error) throw new Error(error)
  return (data as BuilderField[]).map(field => ({ ...field, kind: field.kind ?? 'text' }))
}

export function initialValues(fields: BuilderField[]) {
  return Object.fromEntries(fields.filter(f => f.multiple || f.kind === 'switch').map(f => [f.key, f.multiple ? [] : false]))
}

// 代码面向 src/modules/<module>/pages。静态字符串不能让用户输入的结束标签提前关闭脚本块。
export function vueSnippet(fields: BuilderField[]) {
  const literal = (value: unknown) => JSON.stringify(value, null, 2).replaceAll('<', '\\u003c')
  return [
    '<script setup lang="ts">',
    "import { ref } from 'vue'",
    "import { ElButton } from 'element-plus'",
    "import { View } from '@element-plus/icons-vue'",
    "import DynamicFormDialog, { type FormField } from '../../../components/DynamicFormDialog.vue'",
    "import { t } from '../../localization/locale'",
    '',
    'const fields: FormField[] = ' + literal(fields),
    'const model = ref<Record<string, unknown>>(' + literal(initialValues(fields)) + ')',
    'const open = ref(false)',
    'function submit() {',
    '  open.value = false',
    '}',
    '</script>',
    '',
    '<template>',
    '  <el-button :icon="View" @click="open = true">{{ t(\'common.open\') }}</el-button>',
    '  <DynamicFormDialog v-model="model" :open="open" :title="t(\'devtools.formBuilder.preview\')"',
    '    :fields="fields" @close="open = false" @submit="submit" />',
    '</template>',
  ].join('\n')
}
