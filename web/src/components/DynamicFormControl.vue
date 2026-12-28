<script setup lang="ts">
import ElSelect from './AdaptiveSelect'
import { defineAsyncComponent } from 'vue'
import { ElDatePicker, ElInput, ElInputNumber, ElOption, ElSwitch } from 'element-plus'
import type { FormField } from './DynamicFormDialog.vue'
import { t } from '../modules/localization/locale'

const UserField = defineAsyncComponent(() => import('../modules/oa/UserField.vue'))
defineProps<{ field: FormField; pending?: boolean }>()
const value = defineModel<any>()
</script>

<template>
  <UserField v-if="field.kind === 'user'" v-model="value" :field="field" :disabled="field.disabled || pending" />
  <el-select
    v-else-if="field.kind === 'select'"
    v-model="value"
    filterable
    :remote="!!field.search"
    :remote-method="field.search"
    :loading="field.loading"
    :disabled="field.disabled || pending"
    :multiple="field.multiple"
    :clearable="field.clearable"
    :placeholder="field.placeholder || t('form.pick')"
    :aria-label="field.label"
    :aria-required="field.required"
  >
    <el-option
      v-for="item in field.options || []"
      :key="String(item.value)"
      :label="item.label"
      :value="item.value"
      :disabled="item.disabled"
    />
  </el-select>
  <el-switch
    v-else-if="field.kind === 'switch'"
    v-model="value"
    @keydown.enter.prevent
    :disabled="field.disabled || pending"
    :aria-label="field.label"
    :aria-required="field.required"
  />
  <el-date-picker
    v-else-if="field.kind === 'date' || field.kind === 'datetime'"
    v-model="value"
    :type="field.kind"
    :value-format="field.kind === 'date' ? 'YYYY-MM-DD' : undefined"
    :placeholder="field.placeholder"
    :disabled="field.disabled || pending"
    :aria-label="field.label"
    :aria-required="field.required"
  />
  <el-input-number
    v-else-if="field.kind === 'integer'"
    v-model="value"
    :placeholder="field.placeholder"
    :min="field.min"
    :precision="field.precision"
    :max="field.max"
    :disabled="field.disabled || pending"
    :aria-label="field.label"
    :aria-required="field.required"
  />
  <el-input
    v-else
    v-model="value"
    :type="field.kind === 'password' ? 'password' : field.kind === 'textarea' ? 'textarea' : 'text'"
    :disabled="field.disabled || pending"
    :aria-required="field.required"
    :placeholder="field.placeholder"
    autocomplete="off"
    :aria-label="field.label"
    :show-password="field.kind === 'password'"
    :maxlength="field.max"
  />
</template>
