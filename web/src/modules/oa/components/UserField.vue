<script setup lang="ts">
import { computed } from 'vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import type { FormField } from '../../../components/formRules'
import ListQueryError from '../../../components/ListQueryError.vue'
import { displayError } from '../../../utils/apiClient'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { canReadOaOptions, useOaOptions } from '../composables/useOaOptions'

defineOptions({ inheritAttrs:false })
const props = defineProps<{field:FormField; id?:string; readonly?:boolean; disabled?:boolean}>()
const value = defineModel<unknown>()
const session = useSessionStore()
const permitted = computed(() => canReadOaOptions('USER', session.allowed))
const { data, isFetching, error, refetch } = useOaOptions(() => permitted.value ? 'USER' : '')
const labels = computed(() => {
  const ids = Array.isArray(value.value) ? value.value : [value.value]
  return ids.map(id => data.value?.find(option=>option.value===String(id))?.label || '—').join(' / ') || '—'
})
</script>
<template>
  <span v-if="readonly" class="read-value">{{ labels }}</span>
  <AdaptiveSelect v-else :id="id" :scroll="{ type: 'virtual' }" :model-value="value as string | string[] | undefined" :options="data ?? []" filterable
    :clearable="field.clearable !== false" :multiple="field.multiple" :multiple-limit="100" :aria-label="field.label"
    :aria-required="field.required" :loading="isFetching" :disabled="disabled || !permitted"
    :placeholder="field.placeholder || t('form.pick')" @update:model-value="value=$event" />
  <ListQueryError v-if="error" :error="displayError(error)" retryable @retry="refetch()" />
</template>
