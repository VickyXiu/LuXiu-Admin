<script lang="ts">
import formCreate, { type Api, type Options, type Rule } from '@form-create/tdesign'
import { Button, DatePicker, Form, FormItem, Input, InputNumber, Switch, Textarea } from 'tdesign-vue-next'
import { defineAsyncComponent, nextTick, reactive, shallowRef, watch, type ComponentPublicInstance } from 'vue'
import AdaptiveSelect from './AdaptiveSelect'
import { revealInvalidField, vNativeField } from './nativeField'

// 使用独立的 TDesign 驱动，仅在表单内注册控件，不向业务应用全局注入混入或组件。
const driver = formCreate.factory()
for (const [name, control] of Object.entries({
  tForm:Form, tFormItem:FormItem, tButton:Button, tInput:Input, tTextarea:Textarea, tInputNumber:InputNumber,
  tDatePicker:DatePicker, adaptiveSelect:AdaptiveSelect,
  user:defineAsyncComponent(() => import('../modules/oa/components/UserField.vue')),
})) driver.component(name, control)
driver.directive('nativeField', vNativeField)
const FormCreate = driver.$form()
</script>

<script setup lang="ts">
const props = defineProps<{ rules:Rule[]; values:Record<string, unknown>; disabled?:boolean }>()
const emit = defineEmits<{ change:[key:string, value:unknown]; submit:[] }>()
const renderer = shallowRef<ComponentPublicInstance>()
const api = shallowRef<Api>()
const options: Options = {
  safe:true, row:false, col:false, submitBtn:false, resetBtn:false, forceCoverValue:true,
  form:{ labelAlign:'top', requiredMarkPosition:'right' },
}

// 动态下拉、联动字段与服务端错误会重算规则。保留同一字段的上下文、焦点与输入法状态。
const activeRules = shallowRef<Rule[]>([])
watch(() => props.rules, rules => {
  const next = rules.map(rule => {
    if (!api.value || !rule.field) return rule
    const current = api.value.getRule(rule.field)
    if (!current || current.type !== rule.type) return rule
    api.value.updateRule(rule.field, rule)
    return current
  })
  // FormCreate 通过响应式规则同步外部回填，保留 Rule 类型以避免递归展开子规则类型。
  activeRules.value = reactive(next) as Rule[]
}, { immediate:true })

// 不将 FormCreate 初始化的空字段、联动重载或程序回显写回业务草稿。
function change(key:string, value:unknown, _rule:Rule, _api:Api, programmatic:boolean, initial?:boolean) {
  if (!programmatic && !initial && !props.disabled) emit('change', key, value)
}

async function revealError() {
  await nextTick()
  const root = renderer.value?.$el as HTMLElement | undefined
  const error = root?.querySelector<HTMLElement>('.field-error, .form-request-error')
    ?? root?.querySelector<HTMLElement>('.t-form__controls > .t-input__extra, .t-form-item-tips')
  revealInvalidField(error?.closest<HTMLElement>('.t-form__item') ?? error)
}
async function validate() {
  await nextTick()
  if (!api.value) return false
  try {
    await api.value.validate()
    return true
  } catch {
    await revealError()
    return false
  }
}
defineExpose({ validate, revealError })
</script>

<template>
  <FormCreate ref="renderer" v-model:api="api" :rule="activeRules" :option="options" :model-value="values" :disabled="disabled"
    novalidate @change="change" @submit.capture.prevent.stop="emit('submit')">
    <template #type-switch="{ prop, model }">
      <Switch :model-value="model.value" role="switch" :aria-checked="!!model.value"
        :aria-label="prop.props['aria-label']" :aria-required="prop.props['aria-required']"
        :aria-disabled="prop.props.disabled" :disabled="prop.props.disabled" :tabindex="prop.props.disabled ? -1 : 0"
        @keydown.enter.space.stop.prevent="!prop.props.disabled && model.callback(!model.value)"
        @update:model-value="model.callback" />
    </template>
    <template v-for="(_, name) in $slots" #[name]="args"><slot :name="name" v-bind="args" /></template>
  </FormCreate>
</template>

<style scoped>
.form-create :deep(.private-url input) { -webkit-text-security:disc }
.form-create :deep(.t-input__extra) { position:static; white-space:normal; overflow-wrap:anywhere; line-height:1.45 }
</style>
