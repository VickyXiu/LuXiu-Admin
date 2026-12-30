<script setup lang="ts">
import AdaptiveSelect from './AdaptiveSelect'
import { defineAsyncComponent } from 'vue'
import { DatePicker as TDatePicker, Input as TInput, InputNumber as TInputNumber, Switch as TSwitch, Textarea as TTextarea } from 'tdesign-vue-next'
import { vNativeField } from './nativeField'
import type { FormField } from './DynamicFormDialog.vue'
import { t } from '../modules/localization/locale'

const UserField = defineAsyncComponent(() => import('../modules/oa/UserField.vue'))
defineProps<{ field: FormField; pending?: boolean }>()
const value = defineModel<any>()
</script>

<template>
  <UserField v-if="field.kind === 'user'" v-model="value" :field="field" :disabled="field.disabled || pending" />
  <AdaptiveSelect
    v-else-if="field.kind === 'select'"
    v-model="value"
    filterable
    :options="field.options"
    :remote-method="field.search"
    :loading="field.loading"
    :disabled="field.disabled || pending"
    :multiple="field.multiple"
    :clearable="field.clearable"
    :placeholder="field.placeholder || t('form.pick')"
    :aria-label="field.label"
    :aria-required="field.required"
  />
  <t-switch
    v-else-if="field.kind === 'switch'"
    v-model="value"
    role="switch" :aria-checked="!!value" :aria-disabled="field.disabled || pending"
    :tabindex="field.disabled || pending ? -1 : 0"
    @keydown.enter.space.stop.prevent="!field.disabled && !pending && (value = !value)"
    :disabled="field.disabled || pending"
    :aria-label="field.label"
    :aria-required="field.required"
  />
  <t-date-picker v-native-field
    v-else-if="field.kind === 'date' || field.kind === 'datetime'"
    v-model="value"
    :popup-props="{ overlayClassName: 'form-date-options' }"
    :enable-time-picker="field.kind === 'datetime'"
    :value-type="field.kind === 'date' ? 'YYYY-MM-DD' : 'Date'"
    :placeholder="field.placeholder"
    :disabled="field.disabled || pending"
    :aria-label="field.label"
    :aria-required="field.required"
  />
  <t-input-number v-native-field
    v-else-if="field.kind === 'integer'"
    v-model="value"
    :placeholder="field.placeholder"
    :min="field.min"
    :decimal-places="field.precision"
    :max="field.max"
    :disabled="field.disabled || pending"
    :aria-label="field.label"
    :aria-required="field.required"
  />
  <t-textarea v-else-if="field.kind === 'textarea'" v-native-field v-model="value"
    :disabled="field.disabled || pending" :aria-required="field.required" :aria-label="field.label"
    :placeholder="field.placeholder" :maxlength="field.max" />
  <t-input v-native-field
    v-else
    v-model="value"
    :type="field.kind === 'password' || field.kind === 'url' ? field.kind : 'text'"
    :class="{ 'private-url': field.kind === 'url' }"
    :disabled="field.disabled || pending"
    :aria-required="field.required"
    :placeholder="field.placeholder"
    autocomplete="off"
    :aria-label="field.label"
    :maxlength="field.max"
  />
</template>

<style scoped>
/* Mask sensitive callback URLs without creating a login password field. */
.private-url :deep(input) { -webkit-text-security: disc; }
</style>
