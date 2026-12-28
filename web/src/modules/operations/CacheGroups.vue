<script setup lang="ts">
import { Refresh } from '@element-plus/icons-vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { computed, ref } from 'vue'
import CacheCharts from './components/CacheCharts.vue'
import CacheKeys from './CacheKeys.vue'
import type { CacheSummary } from '../../types/v1.generated'
import { ElButton, ElMessage, ElTableColumn, ElTag } from 'element-plus'
import PageHeader from '../../components/PageHeader.vue'
import ClearableInput from '../../components/ClearableInput.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ListPagination from '../../components/ListPagination.vue'
import { request } from '../../utils/apiClient'
import { useRecordAction } from '../../hooks/useRecordAction'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { cacheGroupLabel } from './monitorFormat'

import type { CacheGroup, ClearSummary } from '../../types/v1.generated'

type Group = { [K in keyof CacheGroup]-?: NonNullable<CacheGroup[K]> }
const session = useSessionStore()
const { data, error, loading, load } = useSnapshot<Group[]>('/ops/cache/groups')
const { data:summary, load:readStats, error:statsError } = useSnapshot<CacheSummary>('/ops/cache/summary')
const selected = ref<string>()
const numeric = (value?: string | null) => value == null ? null : Number(value)
const charts = computed(() => ({
  hitRate:summary.value?.hitRatio, keyspaceHits:numeric(summary.value?.hits), keyspaceMisses:numeric(summary.value?.misses),
  usedMemoryBytes:numeric(summary.value?.usedMemoryBytes), maxMemoryBytes:numeric(summary.value?.maxMemoryBytes),
  memoryUsageRatio:summary.value?.memoryUsageRatio, memoryFragmentationRatio:summary.value?.memoryFragmentationRatio,
  commandStats:summary.value?.commandStats?.map(row => ({ ...row, calls:Number(row.calls), usec:Number(row.usec) })),
}))
function refresh() { return Promise.all([load(),readStats()]) }
onPageVisit(refresh)
const { busy, perform } = useRecordAction()
const keyword = ref('')
const groupName = (item:Group) => cacheGroupLabel(item.groupCode,item.name)
const filtered = computed(() => (data.value ?? []).filter(item =>
  [item.groupCode,item.name,groupName(item)].some(text => text.toLowerCase().includes(keyword.value.trim().toLowerCase()))))
function clear(item:Group) {
  if (item.groupCode === 'session' || !session.allowed('ops.manage') || !item.clearable || loading.value) return
  void perform(async () => {
    const result = await request<ClearSummary>('/ops/cache/clear', { method:'POST', body:{ groupCode:item.groupCode } })
    ElMessage.success(t('operations.cache.cleared', { count:result.deletedCount }))
    await refresh()
  }, t('operations.cache.confirmCategory', { name:groupName(item) }))
}
const { visible, pagination } = useLocalPagination(() => filtered.value, [keyword])
</script>
<template>
  <PageHeader :title="t('operations.cache.title')">
    <template #actions>
      <ClearableInput v-model="keyword" :placeholder="t('common.searchNameCode')" :aria-label="t('common.searchNameCode')" />
      <el-button :icon="Refresh" :loading="loading" :disabled="busy" @click="refresh()">{{ t('common.refresh') }}</el-button>
    </template>
  </PageHeader>
  <ListQueryError :error="error" retryable @retry="load()" />
  <ListQueryError :error="statsError" retryable @retry="readStats()" />
  <CacheCharts v-if="summary && !statsError" :summary="charts" />
  <p class="muted">{{ t('wave.sessionProtection') }}</p>
  <section v-if="!error" class="panel">
    <AdaptiveTable :data="visible" row-key="groupCode" :empty-text="t(loading ? 'common.loading' : 'common.noRecords')">
      <el-table-column :label="t('operations.cache.categories')"><template #default="{row}">{{ groupName(row as Group) }}</template></el-table-column>
      <el-table-column prop="groupCode" :label="t('common.code')" />
      <el-table-column prop="keyCount" :label="t('monitor.keys')" />
      <el-table-column :label="t('common.status')"><template #default="{ row }"><el-tag :type="row.status === 'HEALTHY' ? 'success' : 'warning'">{{ t(row.status === 'HEALTHY' ? 'monitor.healthy' : 'monitor.unhealthy') }}</el-tag></template></el-table-column>
      <el-table-column width="90" fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')">
        <template #default="{ row }">
          <TableActionIcon action="detail" :label="t('wave.inspectKeys')" @click="selected = row.groupCode" />
          <TableActionIcon action="delete" :label="t('operations.cache.clear')" v-if="session.allowed('ops.manage')" :hint="!row.clearable ? t('operations.cache.restricted') : undefined"
            :disabled="busy || loading || !row.clearable || row.groupCode === 'session'" @click="clear(row as Group)" />
        </template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <CacheKeys v-if="selected" :group="selected" @close="selected = undefined" @changed="refresh" />
</template>
