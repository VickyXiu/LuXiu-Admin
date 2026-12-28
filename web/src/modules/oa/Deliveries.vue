<script setup lang="ts">
import { ref } from 'vue'
import { ElButton, ElOption, ElTableColumn } from 'element-plus'
import { Close, Refresh } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import AdaptiveTable from '../../components/AdaptiveTable'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import type { OaDelivery } from '../../types/v1.generated'
import { dateTime } from '../../utils/displayFormatters'
import { t } from '../localization/messages'
import StateTag from './StateTag.vue'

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
  usePaginatedQuery<OaDelivery>(null,()=>'/oa/definitions/'+props.definitionId+'/deliveries',()=>({instanceId:props.instanceId,state:state.value}))
void load()
</script>
<template>
  <PageDialog :model-value="true" append-to-body :title="[t('oa.deliveries'),name].filter(Boolean).join(' · ')" width="min(970px,96vw)" @close="$emit('close')">
    <div class="delivery-filters">
      <AdaptiveSelect v-model="state" clearable :aria-label="t('common.status')" :placeholder="t('common.status')" @change="load(1)">
        <el-option v-for="s in ['PENDING','SENDING','DELIVERED','RETRY','FAILED']" :key="s" :value="s" :label="t('oa.delivery.'+s)" />
      </AdaptiveSelect>
      <el-button :icon="Refresh" :loading="loading" @click="load()">{{ t('common.refresh') }}</el-button>
    </div>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :data="rows" row-key="id" :empty-text="emptyText" data-card-below="780" max-height="45vh">
      <el-table-column :label="t('oa.hookEvents')" min-width="126"><template #default="{row}">{{ t('oa.event.'+row.eventType,{},'—') }}</template></el-table-column>
      <el-table-column :label="t('common.status')" min-width="110"><template #default="{row}"><StateTag :state="row.status" group="delivery" /></template></el-table-column>
      <el-table-column :label="t('oa.attempts')" prop="attempts" width="90" />
      <el-table-column :label="t('oa.nextAttempt')" min-width="158"><template #default="{row}">{{ dateTime(row.nextAttemptAt) }}</template></el-table-column>
      <el-table-column :label="t('oa.deliveryHistory')" min-width="232">
        <template #default="{row}">
          <div v-for="item in row.history" :key="item.at">{{ dateTime(item.at) }} · {{ resultLabel(item.result) }}</div>
          <span v-if="!row.history?.length">{{ resultLabel(row.lastResult) }}</span>
        </template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination :page="page" :total="total" :size="size" @change="load" @size="changeSize" />
    <template #footer><el-button :icon="Close" @click="$emit('close')">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
<style scoped>.delivery-filters { display:flex; gap:8px; margin-bottom:12px }.delivery-filters :first-child { max-width:210px; min-width:0 }</style>
