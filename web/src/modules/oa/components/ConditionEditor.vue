<script setup lang="ts">
import { FormItem as TFormItem, Input as TInput, Option as TOption } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed } from 'vue'
import type { OaCondition } from '../../../types/v1.generated'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import type { BuilderField } from '../../devtools/model/formSchema'
import { supportsOperator, conditionOptions, dictionaryField } from '../model/flow'
import ListQueryError from '../../../components/ListQueryError.vue'
import { displayError } from '../../../utils/apiClient'
import { useConditionDictionaries } from '../composables/useOaOptions'
import OaPicker from './OaPicker.vue'
import ProtocolChoice from './ProtocolChoice.vue'

const props = defineProps<{ rule:OaCondition; fields:BuilderField[]; readonly:boolean }>()
const session = useSessionStore()
const options = computed(() => conditionOptions(props.rule,props.fields,session.dicts))
const compatible = computed(() => props.fields.filter(field =>
  props.rule.source === 'FIELD' ? field.kind === 'integer' : dictionaryField(field)))
const missingField = computed(() => props.rule.source === 'DICT' && !compatible.value.length)
const { data, error, isFetching, refetch } = useConditionDictionaries(
  () => props.rule.source === 'DICT' && !missingField.value && !!props.rule.field && session.allowed('oa.definition.manage'))
const dictionaries = computed(() => (data.value ?? []).filter(({value}) =>
  conditionOptions({...props.rule,dictCode:value},props.fields,session.dicts).length))
function change(source:string) {
  const rule = props.rule
  if (source === rule.source) return
  delete rule.field
  delete rule.dictCode
  rule.source = source
  rule.operator = ''
  rule.value = ''
}
</script>
<template>
  <t-form-item :label="t('oa.condition')" required-mark>
    <ProtocolChoice :model-value="rule.source" code="oa_condition_source" :label="t('oa.condition')" @update:model-value="change" />
  </t-form-item>
  <Transition name="form-feedback">
    <p v-if="missingField" class="field-error mb-3" role="alert">{{ t('oa.noDictionaryField') }}</p>
    <t-form-item v-else-if="rule.source==='DICT' || rule.source==='FIELD'" :label="t('oa.field')" required-mark>
      <AdaptiveSelect v-model="rule.field" filterable clearable :aria-label="t('oa.field')" @change="rule.value='';delete rule.dictCode">
        <t-option v-for="field in compatible" :key="field.key" :value="field.key" :label="field.label" />
      </AdaptiveSelect>
    </t-form-item>
  </Transition>
  <Transition name="form-feedback">
    <t-form-item v-if="rule.source==='DICT' && !missingField && rule.field" :label="t('oa.dictionary')" required-mark>
      <AdaptiveSelect v-model="rule.dictCode" :loading="isFetching" :options="dictionaries" filterable clearable
        :aria-label="t('oa.dictionary')" @change="rule.value=''" />
      <ListQueryError v-if="error" :error="displayError(error)" retryable @retry="refetch()" />
    </t-form-item>
  </Transition>
  <Transition name="form-feedback">
    <div v-if="rule.source && (rule.source !== 'DICT' || (!missingField && rule.field && rule.dictCode))">
      <t-form-item :label="t('oa.operator')" required-mark>
        <ProtocolChoice v-model="rule.operator" code="oa_condition_operator" :filter="value => supportsOperator(rule.source,value)" :label="t('oa.operator')" />
      </t-form-item>
      <t-form-item :label="t('oa.value')" required-mark>
        <AdaptiveSelect v-if="rule.source==='DICT'" v-model="rule.value" clearable filterable :aria-label="t('oa.value')">
          <t-option v-for="entry in options" :key="String(entry.value)" :label="entry.label?.trim() || '—'" :value="String(entry.value)" />
        </AdaptiveSelect>
        <OaPicker v-else-if="rule.source==='ORG' || rule.source==='POSITION'"
          :readonly="readonly" :kind="rule.source" :model-value="rule.value" :label="t('oa.value')"
          @update:model-value="rule.value=typeof $event==='string' ? $event : ''" />
        <t-input v-native-field v-else v-model="rule.value" :aria-label="t('oa.value')" :maxlength="256" inputmode="decimal" clearable />
      </t-form-item>
    </div>
  </Transition>
</template>
