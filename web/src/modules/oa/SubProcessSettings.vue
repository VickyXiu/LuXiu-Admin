<script setup lang="ts">
import { computed } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { ElFormItem, ElOption } from 'element-plus'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import ListQueryError from '../../components/ListQueryError.vue'
import { displayError, request } from '../../utils/apiClient'
import { queryClient, queryScope } from '../../utils/queryClient'
import type { OaDefinitionDetail, OaSubProcess, OaVersionDetail } from '../../types/v1.generated'
import { parseFields, type BuilderField } from '../devtools/formSchema'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { validId } from './formModel'
import OaPicker from './OaPicker.vue'
import ProtocolChoice from './ProtocolChoice.vue'

const props = defineProps<{link:OaSubProcess; fields:BuilderField[]; readonly:boolean; definitionId?:string}>()
const session = useSessionStore()
const {data, error, isFetching, refetch} = useQuery({
  queryKey:computed(()=>['oa-child-fields', queryScope.value, props.link.definitionId] as const),
  enabled:computed(()=>!props.readonly && validId(props.link.definitionId) && session.allowed('oa.definition.view')),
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
  <el-form-item required :label="t('oa.node.SUB_PROCESS')">
    <OaPicker :readonly="readonly" kind="PROCESS" enabled-only :label="t('oa.node.SUB_PROCESS')" :model-value="link.definitionId"
      :exclude="definitionId ? [definitionId] : []" @update:model-value="choose" />
  </el-form-item>
  <el-form-item required :label="t('oa.subMode')">
    <ProtocolChoice v-model="link.mode" group="sub" :codes="['SYNC','ASYNC']" :label="t('oa.subMode')" />
  </el-form-item>
  <ListQueryError v-if="error" :error="displayError(error)" retryable @retry="refetch()" />
  <p v-if="isFetching">{{ t('common.loading') }}</p>
  <p v-if="data?.length" class="hint">{{ t('oa.mapHint') }}</p>
  <el-form-item v-for="field in data" :key="field.key" :label="field.label" :required="field.required"
    :error="field.required && !link.fieldMap?.[field.key] ? t('form.requiredLabel') : ''">
    <AdaptiveSelect filterable clearable :aria-label="field.label" :model-value="link.fieldMap?.[field.key]" @update:model-value="map(field.key,$event)">
      <el-option v-for="item in fields.filter(f=>f.kind===field.kind)" :key="item.key" :label="item.label+' · '+item.key" :value="item.key" />
    </AdaptiveSelect>
  </el-form-item>
  <template v-if="readonly">
    <p v-for="(parent, child) in link.fieldMap" :key="child" class="hint">{{ child }} ← {{ parent }}</p>
  </template>
</template>
<style scoped>
.hint { font-size:13px; line-height:1.6; overflow-wrap:anywhere; color:var(--el-text-color-secondary) }
</style>
