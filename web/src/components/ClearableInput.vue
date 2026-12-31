<script setup lang="ts">
import { nextTick, onMounted, ref, type Component } from 'vue'
import { Button as TButton, Input as TInput } from 'tdesign-vue-next'
import { useFormDisabled } from 'tdesign-vue-next/es/form/hooks'
import { CloseCircleFilledIcon } from 'tdesign-icons-vue-next'
import { t } from '../modules/configuration/composables/localeStore'
import { vNativeField } from './nativeField'

defineOptions({ inheritAttrs: false })
const props = defineProps<{
  modelValue?: string | number | null
  ariaLabel?: string
  placeholder?: string
  disabled?: boolean
  readonly?: boolean
  prefixIcon?: Component
}>()
const emit = defineEmits<{
  'update:modelValue': [value: string | number]
  input: [value: string | number]
  change: [value: string | number]
  clear: []
  keydown: [event: KeyboardEvent]
  keyup: [event: KeyboardEvent]
}>()
const field = ref<InstanceType<typeof TInput>>()
const disabled = useFormDisabled()
const composing = ref(false)
const formLabel = ref('')
const input = () => field.value?.$el.querySelector('input') as HTMLInputElement | undefined
onMounted(() => {
  formLabel.value = input()?.closest('.t-form__item')?.querySelector('.t-form__label')?.textContent?.trim() ?? ''
})
const focus = () => input()?.focus()

function clear() {
  if (disabled.value || props.readonly || composing.value) return
  emit('update:modelValue', '')
  emit('change', '')
  emit('clear')
  emit('input', '')
  void nextTick(focus)
}

function update(value: string | number) {
  emit('update:modelValue', value)
  emit('input', value)
}

defineExpose({ focus, blur: () => input()?.blur(), select: () => input()?.select(), clear })
</script>

<template>
  <t-input ref="field" v-native-field v-bind="$attrs" :model-value="modelValue ?? ''" :placeholder="placeholder"
    :aria-label="ariaLabel" :disabled="disabled" :readonly="readonly"
    @change="update" @change.capture="emit('change', input()?.value ?? '')"
    @compositionstart="composing = true" @compositionend="composing = false"
    @keydown="(_, { e }) => emit('keydown', e)" @keyup="(_, { e }) => emit('keyup', e)">
    <template v-if="prefixIcon || $slots.prefix || $slots.prepend" #prefixIcon>
      <slot name="prepend" />
      <slot name="prefix"><component v-if="prefixIcon" :is="prefixIcon" /></slot>
    </template>
    <template #suffix>
      <t-button v-if="!disabled && !readonly && modelValue != null && modelValue !== ''" type="button"
        class="input-clear-button" variant="text" theme="default" shape="square" size="small"
        :aria-label="[t('appearance.clear'), ariaLabel || formLabel || placeholder].filter(Boolean).join(' ')"
        @mousedown.prevent @click.stop="clear" @keydown.enter.stop.prevent @keyup.enter.stop.prevent="clear">
        <template #icon><CloseCircleFilledIcon /></template>
      </t-button>
      <slot name="suffix" />
      <slot name="append" />
    </template>
  </t-input>
</template>

<style scoped>
.input-clear-button.t-button { color:var(--td-text-color-placeholder) }
.input-clear-button.t-button:is(:hover,:focus-visible) { color:var(--td-text-color-secondary) }
</style>
