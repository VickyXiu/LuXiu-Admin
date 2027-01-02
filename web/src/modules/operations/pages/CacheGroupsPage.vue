<script setup lang="ts">
import { Button as TButton, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import { RefreshIcon as Refresh } from 'tdesign-icons-vue-next'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { computed, ref } from 'vue'
import CacheCharts from '../components/CacheCharts.vue'
import CacheKeys from '../components/CacheKeys.vue'
import type { CacheSummary } from '../../../types/v1.generated'
import PageHeader from '../../../components/PageHeader.vue'
import ClearableInput from '../../../components/ClearableInput.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import { request } from '../../../utils/apiClient'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { onPageVisit, useSnapshot } from '../../collaboration/composables/useActivity'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { cacheGroupLabel } from '../model/monitorFormat'

import type { CacheGroup, ClearSummary } from '../../../types/v1.generated'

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
    MessagePlugin.success(t('operations.cache.cleared', { count:result.deletedCount }))
    await refresh()
  }, t('operations.cache.confirmCategory', { name:groupName(item) }))
}
const { visible, pagination } = useLocalPagination(() => filtered.value, [keyword])
</script>
<template>
  <PageHeader :title="t('operations.cache.title')">
    <template #actions>
      <ClearableInput class="min-w-0 max-w-50" v-model="keyword" :placeholder="t('common.searchNameCode')" :aria-label="t('common.searchNameCode')" />
      <t-button theme="default" variant="outline" :loading="loading" :disabled="busy" @click="refresh()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    </template>
  </PageHeader>
  <ListQueryError :error="error" retryable @retry="load()" />
  <ListQueryError :error="statsError" retryable @retry="readStats()" />
  <CacheCharts v-if="summary && !statsError" :summary="charts" />
  <p class="muted mb-3">{{ t('wave.sessionProtection') }}</p>
  <section v-if="!error" class="panel">
    <AdaptiveTable :data="visible" row-key="groupCode" :empty-text="t(loading ? 'common.loading' : 'common.noRecords')">
      <RecordColumn :title="t('operations.cache.categories')"><template #default="{row}">{{ groupName(row as Group) }}</template></RecordColumn>
      <RecordColumn col-key="keyCount" :title="t('monitor.keys')" />
      <RecordColumn :title="t('common.status')" min-width="128"><template #default="{ row }"><t-tag variant="light-outline" :theme="row.status === 'HEALTHY' ? 'success' : 'warning'">{{ t(row.status === 'HEALTHY' ? 'monitor.healthy' : 'monitor.unhealthy') }}</t-tag></template></RecordColumn>
      <RecordColumn width="90" fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')">
        <template #default="{ row }">
          <TableActionIcon action="detail" :label="t('wave.inspectKeys')" @click="selected = row.groupCode" />
          <TableActionIcon action="delete" :label="t('operations.cache.clear')" v-if="session.allowed('ops.manage')" :hint="!row.clearable ? t('operations.cache.restricted') : undefined"
            :disabled="busy || loading || !row.clearable || row.groupCode === 'session'" @click="clear(row as Group)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <CacheKeys v-if="selected" :group="selected" @close="selected = undefined" @changed="refresh" />
</template>
