<script setup lang="ts">
import { FormItem as TFormItem, Option as TOption } from 'tdesign-vue-next'
import { computed } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import ListQueryError from '../../../components/ListQueryError.vue'
import { displayError, request } from '../../../utils/apiClient'
import { queryClient, queryScope } from '../../../utils/queryClient'
import type { OaDefinitionDetail, OaSubProcess, OaVersionDetail } from '../../../types/v1.generated'
import { parseFields, type BuilderField } from '../../devtools/model/formSchema'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { fieldFeedback, validId } from '../model/formModel'
import OaPicker from './OaPicker.vue'
import ProtocolChoice from './ProtocolChoice.vue'

const props = defineProps<{link:OaSubProcess; fields:BuilderField[]; readonly:boolean; definitionId?:string}>()
const session = useSessionStore()
const {data, error, isFetching, refetch} = useQuery({
  queryKey:computed(()=>['oa-child-fields', queryScope.value, props.link.definitionId] as const),
  enabled:computed(()=>validId(props.link.definitionId) && session.allowed('oa.definition.view') &&
    (!props.readonly || !!Object.keys(props.link.fieldMap ?? {}).length)),
  gcTime:0,
  queryFn:async ({signal,queryKey})=>{
    const base='/oa/definitions/'+queryKey[2]
    const {definition}=await request<OaDefinitionDetail>(base,{signal})
    if (!definition?.publishedVersion) throw new Error(t('error.OA_SUBPROCESS_INVALID'))
    const info=await request<OaVersionDetail>(base+'/versions/'+definition.publishedVersion,{signal})
    const access=info.nodes?.[0]?.fieldPermissions
    return parseFields(JSON.stringify(info.fields ?? [])).filter(f=>access?.[f.key]==='EDIT')
  },
},queryClient)
function choose(id?:string|string[]) {
  if (props.readonly || props.link.definitionId === id) return
  props.link.definitionId = typeof id==='string' ? id : ''
  delete props.link.fieldMap
}
function map(key:string, source?:string) {
  const fields = props.link.fieldMap ??= {}
  if (source) fields[key] = source
  else delete fields[key]
}
</script>
<template>
  <t-form-item required-mark :label="t('oa.node.SUB_PROCESS')">
    <OaPicker :readonly="readonly" kind="PROCESS" enabled-only :label="t('oa.node.SUB_PROCESS')" :model-value="link.definitionId"
      :exclude="definitionId ? [definitionId] : []" @update:model-value="choose" />
  </t-form-item>
  <t-form-item required-mark :label="t('oa.subMode')">
    <ProtocolChoice v-model="link.mode" code="oa_sub_mode" :label="t('oa.subMode')" />
  </t-form-item>
  <ListQueryError v-if="error" :error="displayError(error)" retryable @retry="refetch()" />
  <p v-if="isFetching">{{ t('common.loading') }}</p>
  <p v-if="!readonly && data?.length" class="hint">{{ t('oa.mapHint') }}</p>
  <t-form-item v-for="field in readonly ? [] : data" :key="field.key" :label="field.label" :required-mark="field.required"
    v-bind="fieldFeedback(field.required && !link.fieldMap?.[field.key] ? t('form.requiredLabel') : '')">
    <AdaptiveSelect filterable clearable :aria-label="field.label" :model-value="link.fieldMap?.[field.key]" @update:model-value="map(field.key,$event)">
      <t-option v-for="item in fields.filter(f=>f.kind===field.kind)" :key="item.key" :label="item.label || '—'" :value="item.key" />
    </AdaptiveSelect>
  </t-form-item>
  <template v-if="readonly">
    <p v-for="(parent, child) in link.fieldMap" :key="child" class="hint">{{ data?.find(field=>field.key===child)?.label || '—' }} ← {{ fields.find(field=>field.key===parent)?.label || '—' }}</p>
  </template>
</template>
<style scoped>
.hint { font-size:var(--td-font-size-body-small); line-height:1.6; overflow-wrap:anywhere; color:var(--td-text-color-secondary) }
</style>
