<script setup lang="ts">
import { computed, defineAsyncComponent, shallowRef, watch } from 'vue'
import { ElButton, ElIcon, ElMessage, ElOption, ElRadioGroup, ElRadio, ElRadioButton, ElCheckboxGroup, ElCheckbox, useFormItem } from 'element-plus'
import { Plus, Setting, TopRight } from '@element-plus/icons-vue'
import type { DictType } from '../types/v1.generated'
import { type DictOption, useSessionStore } from '../modules/identity/stores/sessionStore'
import { canMaintainOptions, findDictionaryType } from '../modules/directory/dictionaryStatus'
import { writable } from '../modules/directory/resources'
import { dictionaryLabel, localeState, t } from '../modules/localization/messages'
import DictTag from './DictTag.vue'
import AdaptiveSelect from './AdaptiveSelect'

defineOptions({ inheritAttrs: false })
const DictOptionDialog = defineAsyncComponent(() => import('./DictOptionDialog.vue'))
type Value = string | number
const props = withDefaults(defineProps<{
  code: string
  mode?: 'tag' | 'select' | 'radio' | 'radio-button' | 'checkbox'
  modelValue?: Value | Value[] | null
  multiple?: boolean
  numeric?: boolean
  disabled?: boolean
  options?: DictOption[]
  filter?: (item: DictOption) => boolean
  formatter?: (item: DictOption) => string
}>(), { mode: 'tag' })
const emit = defineEmits<{ 'update:modelValue': [value: Value | Value[] | undefined]; change: [value: Value | Value[] | undefined] }>()
const session = useSessionStore()
const values = computed(() => Array.isArray(props.modelValue) ? props.modelValue : props.modelValue == null || props.modelValue === '' ? [] : [props.modelValue])
const numeric = computed(() => props.numeric || typeof values.value[0] === 'number')
const entries = computed(() => {
  const source = props.options ?? (Object.hasOwn(session.dicts, props.code) ? session.dicts[props.code] : [])
  return source.filter(item => !props.filter || props.filter(item)).map(item => ({
    ...item, label: props.formatter?.(item) ?? dictionaryLabel(props.code, item),
    value: numeric.value && Number.isFinite(Number(item.value)) ? Number(item.value) : String(item.value),
  }))
})
const tags = computed<DictOption[]>(() => values.value.flatMap<DictOption>(value => {
  const option = entries.value.find(item => String(item.value) === String(value))
  return option ?? (props.filter ? [] : [{ label: String(value), value }])
}))
const multi = computed(() => props.multiple || props.mode === 'checkbox')
const selected = computed(() => values.value.map(v => numeric.value ? Number(v) : String(v)))
function update(value: Value | Value[] | undefined) {
  emit('update:modelValue', value)
  emit('change', value)
}
const { form } = useFormItem()
const select = shallowRef<InstanceType<typeof AdaptiveSelect>>()
const dictionary = shallowRef<DictType>()
const adding = shallowRef(false)
const eligible = computed(() => props.mode === 'select' && props.options === undefined && !props.disabled &&
  !form?.disabled && canMaintainOptions(session, props.code))
const maintainable = computed(() => eligible.value && dictionary.value?.code === props.code &&
  writable(session, 'dict-items', undefined, dictionary.value))
watch([() => props.code, () => session.epoch, () => session.tenant?.id, eligible], () => {
  adding.value = false
  dictionary.value = undefined
})
async function openOptions(open: boolean) {
  if (!open || !eligible.value) return
  const code = props.code, epoch = session.epoch, language = localeState.code
  try {
    const type = await findDictionaryType(session, code)
    if (eligible.value && code === props.code && epoch === session.epoch && language === localeState.code)
      dictionary.value = type ?? undefined
  } catch {
    // 辅助查询失败时仍允许使用已有选项。
    if (code === props.code && epoch === session.epoch) dictionary.value = undefined
  }
}
function addOption() {
  if (!maintainable.value) return
  select.value?.blur()
  adding.value = true
}
function added(value: string) {
  adding.value = false
  const option = entries.value.find(item => String(item.value) === (numeric.value ? String(Number(value)) : value))
  if (!option || Number(option.status) === 2 || !maintainable.value) {
    ElMessage.warning(t('dictionary.notSelectable'))
    return
  }
  update(multi.value ? [...new Set([...selected.value, option.value])] : option.value)
  ElMessage.success(t('common.saved'))
}
// 字典元数据只能影响标签本身的颜色及边框，不能定位元素或载入远程内容。
function colors(style?: string) {
  const result: Record<string, string> = {}
  for (const part of style?.split(';') ?? []) {
    const [key, value] = part.split(':').map(s => s.trim())
    if (['color', 'border-color', 'background-color'].includes(key) && /^(#[\da-f]{3,8}|[a-z]+|rgba?\([\d., %]+\))$/i.test(value)) result[key] = value
  }
  return result
}
</script>
<template>
  <span v-if="mode === 'tag'" class="sys-dict" v-bind="$attrs">
    <DictTag v-for="item in tags" :key="item.value" :label="item.label" :list-class="item.tagType"
      :tag-style="colors(item.styleSetting)" :tag-class="item.classSetting" />
    <template v-if="!tags.length">—</template>
  </span>
  <template v-else-if="mode === 'select'">
    <AdaptiveSelect ref="select" filterable v-bind="$attrs" :multiple="multiple" :disabled="disabled || form?.disabled"
      :model-value="multi ? selected : selected[0]" @update:model-value="update" @visible-change="openOptions">
      <el-option v-for="item in entries" :key="item.value" :label="item.label" :value="item.value" :disabled="Number(item.status) === 2" />
      <template v-if="maintainable" #footer>
        <div class="dict-quick-actions" @mousedown.prevent>
          <el-button link type="primary" :icon="Plus" @click.stop="addOption">{{ t('dictionary.addOption') }}</el-button>
          <el-button tag="a" link :icon="Setting" :href="'/dicts?dictTypeId=' + dictionary!.id" target="_blank" rel="noopener noreferrer"
            @click.stop="select?.blur()">{{ t('dictionary.manageAll') }}<el-icon class="el-icon--right"><TopRight /></el-icon></el-button>
        </div>
      </template>
    </AdaptiveSelect>
    <DictOptionDialog v-if="adding && maintainable && dictionary" :dictionary="dictionary" :numeric="numeric"
      @close="adding=false" @saved="added" />
  </template>
  <el-checkbox-group v-else-if="mode === 'checkbox'" v-bind="$attrs" :disabled="disabled || form?.disabled" :model-value="selected" @update:model-value="update">
    <el-checkbox v-for="item in entries" :key="item.value" :value="item.value" :disabled="Number(item.status) === 2">{{ item.label }}</el-checkbox>
  </el-checkbox-group>
  <el-radio-group v-else v-bind="$attrs" :disabled="disabled || form?.disabled" :model-value="selected[0]" @update:model-value="value => update(value as Value)">
    <component :is="mode === 'radio-button' ? ElRadioButton : ElRadio" v-for="item in entries"
      :key="item.value" :value="item.value" :disabled="Number(item.status) === 2">{{ item.label }}</component>
  </el-radio-group>
</template>
<style scoped>
.sys-dict { display:inline-flex; gap:4px; flex-wrap:wrap; max-width:100% }
.dict-quick-actions { display:flex; align-items:center; justify-content:space-between; flex-wrap:wrap; gap:4px 8px }
.dict-quick-actions .el-button { margin:0; min-height:30px; padding:2px 0; font-size:13px; text-decoration:none }
.dict-quick-actions .el-icon--right { margin-inline-start:4px }
</style>
