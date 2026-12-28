<script setup lang="ts">
/** 单行清空操作复用 ElInput.clear，保留原来的 v-model、change、clear、input 事件及校验次序。 */
import { nextTick, ref } from 'vue'
import { ElInput, useFormDisabled, useFormItem, type InputInstance } from 'element-plus'
import { CircleClose } from '@element-plus/icons-vue'
import { t } from '../modules/localization/locale'

defineOptions({ inheritAttrs: false })
const props = withDefaults(defineProps<{
  modelValue?: string | number | null
  ariaLabel?: string
  placeholder?: string
  disabled?: boolean
  readonly?: boolean
}>(), { disabled: undefined })
const field = ref<InputInstance>()
const disabled = useFormDisabled()
const { formItem } = useFormItem()
const focus = () => field.value?.focus()

function clear(event?: MouseEvent) {
  if (disabled.value || props.readonly || field.value?.isComposing) return
  field.value?.clear(event)
  void nextTick(focus)
}

defineExpose({ focus, blur: () => field.value?.blur(), select: () => field.value?.select(), clear })
</script>

<template>
  <el-input ref="field" v-bind="$attrs" :model-value="modelValue" :placeholder="placeholder"
    :aria-label="ariaLabel" :disabled="disabled" :readonly="readonly">
    <template #suffix>
      <!-- Enter 在松键后清空，避免焦点返回时误触输入框的 keyup.enter 查询。 -->
      <button
        v-if="!disabled && !readonly && modelValue != null && modelValue !== ''" type="button"
        class="input-clear-button"
        :aria-label="[t('appearance.clear'), ariaLabel || formItem?.label || placeholder].filter(Boolean).join(' ')"
        @mousedown.prevent @click.stop="clear" @keydown.enter.stop.prevent @keyup.enter.stop.prevent="clear()"
      >
        <CircleClose aria-hidden="true" />
      </button>
      <slot name="suffix" />
    </template>
    <template v-if="$slots.prefix" #prefix><slot name="prefix" /></template>
    <template v-if="$slots.prepend" #prepend><slot name="prepend" /></template>
    <template v-if="$slots.append" #append><slot name="append" /></template>
  </el-input>
</template>

<style scoped>
.input-clear-button {
  display: inline-grid;
  place-items: center;
  width: 30px;
  height: 30px;
  padding: 0;
  border: 0;
  border-radius: 7px;
  color: var(--muted, var(--lx-ink-muted));
  background: transparent;
  cursor: pointer;
}
.input-clear-button svg { width: 16px; height: 16px; }
.input-clear-button:hover:enabled { color: var(--lx-ink); background: var(--lx-surface-subtle); }
.input-clear-button:focus-visible { outline: 2px solid var(--lx-accent-text); outline-offset: 1px; }
.input-clear-button:disabled { cursor: not-allowed; opacity: .45; }
@media (pointer: coarse) {
  .input-clear-button { min-width: 34px; min-height: 34px; }
}
</style>
