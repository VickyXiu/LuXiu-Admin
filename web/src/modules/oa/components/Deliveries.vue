<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import SysDict from '../../../components/SysDict.vue'
import { ref } from 'vue'
import { CloseIcon as Close, RefreshIcon as Refresh } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import type { OaDelivery } from '../../../types/v1.generated'
import { dateTime } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import StateTag from './StateTag.vue'

const session=useSessionStore()
const props=defineProps<{definitionId:string; instanceId?:string; name?:string|null}>()
defineEmits<{close:[]}>()
const state=ref<string>()
function resultLabel(result?:string|null) {
  const code = result?.trim()
  if (!code) return '—'
  if (/^[1-5]\d{2}$/.test(code)) return t('openapi.httpStatus') + ' ' + code
  return t('oa.deliveryResult.' + code, {}, '—')
}
const {rows,page,total,size,loading,error,emptyText,retry,retryable,load,changeSize} =
  usePaginatedQuery<OaDelivery>(()=>'/oa/definitions/'+props.definitionId+'/deliveries',()=>({instanceId:props.instanceId,state:state.value}))
void load()
</script>
<template>
  <PageDialog :model-value="true" :title="[t('oa.deliveries'),name].filter(Boolean).join(' · ')" width="min(970px,96vw)" @close="$emit('close')">
    <div class="delivery-filters mb-3 flex min-w-0 items-center gap-2">
      <SysDict mode="select" code="oa_delivery_state" v-model="state" clearable :aria-label="t('common.status')" :placeholder="t('common.status')" @change="load(1)" />
      <t-button theme="default" variant="outline" :loading="loading" @click="load()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    </div>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :data="rows" row-key="id" :empty-text="emptyText" data-card-below="780" max-height="45vh">
      <RecordColumn :title="t('oa.hookEvents')" min-width="126"><template #default="{row}">{{ session.dicts.oa_hook_event?.find(item=>item.value === row.eventType)?.label || '—' }}</template></RecordColumn>
      <RecordColumn :title="t('common.status')" min-width="148"><template #default="{row}"><StateTag :state="row.status" group="delivery" /></template></RecordColumn>
      <RecordColumn :title="t('oa.attempts')" col-key="attempts" width="90" />
      <RecordColumn :title="t('oa.nextAttempt')" min-width="158"><template #default="{row}">{{ dateTime(row.nextAttemptAt) }}</template></RecordColumn>
      <RecordColumn :title="t('oa.deliveryHistory')" min-width="232">
        <template #default="{row}">
          <div v-for="item in row.history" :key="item.at">{{ dateTime(item.at) }} · {{ resultLabel(item.result) }}</div>
          <span v-if="!row.history?.length">{{ resultLabel(row.lastResult) }}</span>
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination :page="page" :total="total" :size="size" @change="load" @size="changeSize" />
    <template #footer><t-button theme="default" variant="outline" @click="$emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
<style scoped>.delivery-filters :first-child { flex:1; max-width:212px; min-width:0 }</style>
