<script setup lang="ts">
import { computed, defineAsyncComponent, shallowRef, watch } from 'vue'
import { Button as TButton, MessagePlugin, RadioGroup as TRadioGroup, Radio as TRadio, RadioButton as TRadioButton, CheckboxGroup as TCheckboxGroup, Checkbox as TCheckbox } from 'tdesign-vue-next'
import { useFormDisabled } from 'tdesign-vue-next/es/form/hooks'
import { AddIcon, SettingIcon, JumpIcon } from 'tdesign-icons-vue-next'
import type { DictType } from '../types/v1.generated'
import { type DictOption, useSessionStore } from '../modules/tenancy/composables/sessionStore'
import { canMaintainOptions, findDictionaryType } from '../modules/configuration/api/dictionaryStatus'
import { writable } from '../modules/organization/model/resources'
import { localeState, t } from '../modules/configuration/composables/messageStore'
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
    ...item, label: props.formatter?.(item) ?? (item.label?.trim() || '—'),
    value: numeric.value && Number.isFinite(Number(item.value)) ? Number(item.value) : String(item.value),
  }))
})
const tags = computed<DictOption[]>(() => values.value.flatMap<DictOption>(value => {
  const option = entries.value.find(item => String(item.value) === String(value))
  return option ?? []
}))
const multi = computed(() => props.multiple || props.mode === 'checkbox')
const selected = computed(() => values.value.map(v => numeric.value ? Number(v) : String(v)))
function update(value: Value | Value[] | undefined) {
  emit('update:modelValue', value)
  emit('change', value)
}
const formDisabled = useFormDisabled()
const choices = computed(() => entries.value.map(({ label, value, status }) => ({ label, value, disabled: Number(status) === 2 })))
const select = shallowRef<{ blur: () => void }>()
const dictionary = shallowRef<DictType>()
const adding = shallowRef(false)
const eligible = computed(() => props.mode === 'select' && props.options === undefined && !formDisabled.value && canMaintainOptions(session, props.code))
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
    MessagePlugin.warning(t('dictionary.notSelectable'))
    return
  }
  update(multi.value ? [...new Set([...selected.value, option.value])] : option.value)
  MessagePlugin.success(t('common.saved'))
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
  <span v-if="mode === 'tag'" class="sys-dict inline-flex max-w-full flex-wrap gap-1" v-bind="$attrs">
    <DictTag v-for="item in tags" :key="item.value" :label="item.label" :list-class="item.tagType"
      :tag-style="colors(item.styleSetting)" :tag-class="item.classSetting" />
    <template v-if="!tags.length">—</template>
  </span>
  <template v-else-if="mode === 'select'">
    <AdaptiveSelect ref="select" filterable v-bind="$attrs" :multiple="multiple" :disabled="formDisabled"
      :options="choices" :model-value="multi ? selected : selected[0]" @update:model-value="update" @visible-change="openOptions">
      <template v-if="maintainable" #footer>
        <div class="dict-quick-actions flex flex-wrap items-center justify-between gap-1 border-t border-divider p-1" @mousedown.prevent>
          <t-button variant="text" theme="primary" size="small" @click.stop="addOption"><template #icon><AddIcon /></template>{{ t('dictionary.addOption') }}</t-button>
          <t-button variant="text" size="small" theme="default" :href="'/dicts?dictTypeId=' + dictionary!.id" target="_blank" rel="noopener noreferrer"
            @click.stop="select?.blur()"><template #icon><SettingIcon /></template>{{ t('dictionary.manageAll') }}<JumpIcon /></t-button>
        </div>
      </template>
    </AdaptiveSelect>
    <DictOptionDialog v-if="adding && maintainable && dictionary" :dictionary="dictionary" :numeric="numeric"
      @close="adding=false" @saved="added" />
  </template>
  <t-checkbox-group v-else-if="mode === 'checkbox'" v-bind="$attrs" :disabled="formDisabled" :model-value="selected" @change="values => update(values as Value[])">
    <t-checkbox v-for="item in entries" :key="item.value" :value="item.value" :disabled="Number(item.status) === 2">{{ item.label }}</t-checkbox>
  </t-checkbox-group>
  <t-radio-group v-else v-bind="$attrs" :disabled="formDisabled" :model-value="selected[0]" @change="value => update(value as Value)">
    <component :is="mode === 'radio-button' ? TRadioButton : TRadio" v-for="item in entries"
      :key="item.value" :value="item.value" :disabled="Number(item.status) === 2">{{ item.label }}</component>
  </t-radio-group>
</template>
