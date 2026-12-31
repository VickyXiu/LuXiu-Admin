<script setup lang="ts">
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { computed } from 'vue'
import { displayError } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { canReadOaOptions, useOaOptions } from '../composables/useOaOptions'
import { validId } from '../model/formModel'

const props = defineProps<{
  modelValue?: string | string[] | null
  kind: string
  label: string
  multiple?: boolean
  readonly?: boolean
  disabled?: boolean
  enabledOnly?: boolean
  exclude?: string[]
}>()
defineEmits<{ 'update:modelValue': [value: string | string[] | undefined] }>()
const session = useSessionStore()
const ids = computed(() => Array.isArray(props.modelValue) ? props.modelValue : [props.modelValue])
const lookup = computed(() => !props.readonly || (ids.value.some(validId) && canReadOaOptions(props.kind, session.allowed)))
const { data, isFetching, error, refetch } = useOaOptions(() => lookup.value ? props.kind : '', () => props.enabledOnly && !props.readonly)
const names = computed(() => {
  if (!lookup.value || error.value || !data.value?.length) return '—'
  const byId = new Map(data.value.map(option => [option.value, option.name]))
  const selected = ids.value.map(id => id && byId.get(id))
  return selected.some(Boolean) ? selected.map(name => name || '—').join(' / ') : '—'
})
const options = computed(() => {
  const exclude = new Set(props.exclude)
  return (data.value ?? []).filter(option => !exclude.has(option.value))
})
const unavailable = computed(() => !!data.value && ids.value.some(id => id && !options.value.some(item => item.value === id)))
</script>
<template>
  <span v-if="readonly" class="oa-picker-value" :aria-busy="isFetching">{{ names }}</span>
  <div v-else class="oa-picker">
    <AdaptiveSelect :scroll="{ type:'virtual' }" :model-value="modelValue ?? undefined" :options="options" filterable clearable
      :multiple="multiple" :multiple-limit="100" :disabled="disabled" :loading="isFetching"
      :aria-label="label" :placeholder="t('oa.selectHint')" @update:model-value="$emit('update:modelValue', $event)" />
    <ListQueryError v-if="error" :error="displayError(error)" retryable @retry="refetch()" />
    <Transition name="form-feedback"><small v-if="unavailable" role="alert">{{ t('oa.invalidOption') }}</small></Transition>
  </div>
</template>
<style scoped>
.oa-picker { width:100%; min-width:0 }
.oa-picker-value { min-width:0; overflow-wrap:anywhere; color:var(--td-text-color-primary); line-height:1.6 }
.oa-picker small { color:var(--td-error-color); overflow-wrap:anywhere }
</style>
