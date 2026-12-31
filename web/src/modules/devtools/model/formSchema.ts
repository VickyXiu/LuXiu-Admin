import type { FormField } from '../../../components/formRules'
import { validSpan } from '../../../components/formGrid'
import { t } from '../../configuration/composables/messageStore'
import { fieldKinds, type FieldKind } from '../composables/useFieldKinds'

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

export function changeKind(field: BuilderField, kind: FieldKind) {
  if (field.kind === kind) return
  for (const key of ['options', 'multiple', 'clearable', 'min', 'max', 'precision'] as const) delete field[key]
  field.kind = kind
  if (kind === 'select') field.options = []
  if (kind === 'integer') field.precision = 0
}

export function newField(fields: BuilderField[], kind: FieldKind, label = t(fieldKinds[kind])): BuilderField {
  const field: BuilderField = { key: nextKey(fields, kind), kind: 'text', label }
  changeKind(field, kind)
  return field
}

// 示例按当前租户可用控件生成，示例的选项也使用同一份字典。
export function exampleFields(kinds: { value:FieldKind; label:string }[]): BuilderField[] {
  return kinds.map(({ value, label }) => {
    const field = newField([], value, label)
    if (value === 'select') field.options = kinds.map(item => ({ ...item }))
    return field
  })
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
  return Object.fromEntries(fields.filter(f => f.multiple).map(f => [f.key, []]))
}

// 代码面向 src/modules/<module>/pages。静态字符串不能让用户输入的结束标签提前关闭脚本块。
export function vueSnippet(fields: BuilderField[]) {
  const literal = (value: unknown) => JSON.stringify(value, null, 2).replaceAll('<', '\\u003c')
  return [
    '<script setup lang="ts">',
    "import { ref } from 'vue'",
    "import { Button as TButton } from 'tdesign-vue-next'",
    "import { BrowseIcon } from 'tdesign-icons-vue-next'",
    "import DynamicFormDialog, { type FormField } from '../../../components/DynamicFormDialog.vue'",
    "import { t } from '../../configuration/composables/localeStore'",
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
    '  <t-button theme="primary" @click="open = true"><template #icon><BrowseIcon /></template>{{ t(\'common.open\') }}</t-button>',
    '  <DynamicFormDialog v-model="model" :open="open" :title="t(\'devtools.formBuilder.preview\')"',
    '    :fields="fields" @close="open = false" @submit="submit" />',
    '</template>',
  ].join('\n')
}
