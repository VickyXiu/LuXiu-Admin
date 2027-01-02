<script setup lang="ts">
import TableEmpty from '../../../components/TableEmpty.vue'
import { computed, toRaw, toRef } from 'vue'
import { refDebounced } from '@vueuse/core'
import { useQuery } from '@tanstack/vue-query'
import type { OaPreviewInput, OaRouteStep } from '../../../types/v1.generated'
import { displayError, request } from '../../../utils/apiClient'
import { queryClient, queryScope } from '../../../utils/queryClient'
import ListQueryError from '../../../components/ListQueryError.vue'
import { localeState, t } from '../../configuration/composables/messageStore'
import RouteSteps from './RouteSteps.vue'

const props=defineProps<{id:string; input?:OaPreviewInput}>()
const delayed=refDebounced(toRef(props,'input'),320)
const ready=computed(()=>!!props.input && toRaw(props.input)===toRaw(delayed.value))
const {data,error,isFetching,refetch}=useQuery({
  queryKey:computed(()=>['oa-preview',queryScope.value,localeState.code,props.id,delayed.value] as const),
  enabled:ready, gcTime:0, retry:false,
  queryFn:({queryKey,signal})=>request<OaRouteStep[]>('/oa/definitions/'+queryKey[3]+'/preview-route',{
    method:'POST',body:queryKey[4],signal,
  }),
},queryClient)
</script>
<template>
  <section class="route-preview" aria-live="polite">
    <strong>{{ t('oa.previewRoute') }}</strong>
    <p v-if="!input">{{ t('oa.previewNeedsData') }}</p>
    <p v-else-if="!ready || isFetching">{{ t('common.loading') }}</p>
    <ListQueryError v-else-if="error" :error="displayError(error)" retryable @retry="refetch()" />
    <template v-else-if="data?.length">
      <RouteSteps :steps="data" />
      <p>{{ t('oa.routeNote') }}</p>
    </template>
    <TableEmpty v-else />
  </section>
</template>
<style scoped>
.route-preview { padding:var(--panel-inset,16px); background:var(--td-bg-color-secondarycontainer); border-radius:8px; overflow-wrap:anywhere }
.route-preview p { margin:8px 0 0; color:var(--td-text-color-secondary); font-size:var(--td-font-size-body-small); line-height:1.55 }
</style>
