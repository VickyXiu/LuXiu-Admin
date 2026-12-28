<script setup lang="ts">
import { RefreshRight, Search } from '@element-plus/icons-vue'
import { ref, shallowRef } from 'vue'
import { ElButton, ElLoadingDirective as vLoading, ElTableColumn } from 'element-plus'
import { usePaginatedQuery } from '../hooks/usePaginatedQuery'
import { useTableTools } from '../hooks/useTableTools'
import { onPageVisit } from '../modules/collaboration/activity'
import { t } from '../modules/localization/messages'
import type { Row } from '../utils/apiClient'
import { dateTime } from '../utils/displayFormatters'
import RowActions from './RowActions'
import AdaptiveTable from './AdaptiveTable'
import ClearableInput from './ClearableInput.vue'
import ListPagination from './ListPagination.vue'
import ListQueryError from './ListQueryError.vue'
import PageHeader from './PageHeader.vue'
import FilterToolbar from './FilterToolbar.vue'
import SysDict from './SysDict.vue'
import TableRightToolbar from './TableRightToolbar.vue'

const props = defineProps<{
  title: string; path: string; labels: Record<string,string>; rowKey?: string
  initialFilters?: Row; actionsWidth?: number; widths?: Record<string, number>
  fixedFilters?: Row; hideKeyword?: boolean; columnKey?: string
}>()
const keys = Object.keys(props.labels)
const dense = keys.length >= 10
const timeField = (key: string) => /At$|Time$/.test(key)
function fixedWidth(key: string) {
  if (!dense && timeField(key)) return 158
  if (key === 'statusCode') return 74
  if (key === 'durationMs' || key === 'lastDurationMs') return 84
  if (key === 'status') return props.widths?.status ?? 96
  if (['level','source','instanceLocal','hasSecret','paperSize','orientation'].includes(key)) return dense ? 65 : 82
  if (['reused','attempt','batchCount','logType','httpMethod','lastStatus'].includes(key)) return 72
}
function minimum(key: string, first: boolean) {
  if (props.widths?.[key]) return props.widths[key]
  if (['traceId','appKey','requestPath','endpoint','lastMessage','detail','message','exceptionType','description'].includes(key)) return 168
  if (['scope','resource','instanceId','operatorAccount','action','nodeId','cronExpression'].includes(key)) return 128
  if (dense) return timeField(key) ? 150 : first ? 112 : 82
  return first ? 136 : 94
}
const tools = useTableTools(null, props.columnKey ?? props.path, Object.fromEntries(Object.entries(props.labels).slice(1)))
const filters = ref<Row>({ ...props.initialFilters })
const submitted = shallowRef<Row>({ ...props.initialFilters })
const { rows, page, size, total, loading, error, retryable, emptyText, load, changeSize, retry } =
  usePaginatedQuery(null, () => props.path, () => ({ ...submitted.value, ...props.fixedFilters }))
function search() {
  submitted.value = { ...filters.value }
  return load(1)
}
function reset() {
  filters.value = {}
  return search()
}
onPageVisit(() => load())
defineExpose({ load, rows })
</script>
<template>
  <PageHeader :title="t(title)">
    <template v-if="$slots.tabs" #tabs><slot name="tabs" /></template>
    <template #actions>
      <slot name="header" :filters="submitted" :loading="loading" />
      <TableRightToolbar :tools="tools" :loading="loading" @refresh="load()" />
    </template>
  </PageHeader>
  <FilterToolbar :expanded="tools.showFilters" @search="search">
    <ClearableInput v-if="!hideKeyword" v-model="filters.keyword" :placeholder="t('space.search')" :aria-label="t('space.search')" />
    <slot name="filters" :filters="filters" />
    <div class="inline-actions filter-actions">
      <el-button :icon="Search" type="primary" native-type="submit">{{ t('common.search') }}</el-button>
      <el-button :icon="RefreshRight" @click="reset">{{ t('common.reset') }}</el-button>
    </div>
    <template v-if="$slots['toolbar-actions']" #actions>
      <slot name="toolbar-actions" :filters="submitted" :loading="loading" />
    </template>
  </FilterToolbar>
  <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
  <section class="panel">
    <AdaptiveTable :class="{ 'dense-records': dense }" v-loading="loading" :data="rows" :row-key="rowKey || 'id'" :empty-text="emptyText" data-card-below="780">
      <template v-for="(key, i) in [keys[0], ...tools.visibleIds]" :key="key">
        <el-table-column :label="t(labels[key])" :prop="key" :show-overflow-tooltip="key !== 'status'"
          :width="fixedWidth(key)" :min-width="minimum(key, i === 0)"
          :class-name="/^(code|appKey|traceId|requestPath|endpoint|scope|tableName)$/.test(key) ? 'mono' : ''">
          <template #default="{ row, $index }">
            <slot v-if="$index >= 0" :name="key" :row="row" :loading="loading">
              <template v-if="row[key] == null || (typeof row[key] === 'string' && !row[key].trim())">—</template>
              <SysDict v-else-if="key === 'status'" code="common_status" :model-value="row.status" />
              <template v-else-if="timeField(key)">{{ dateTime(row[key]) }}</template>
              <template v-else>{{ row[key] }}</template>
            </slot>
          </template>
        </el-table-column>
      </template>
      <el-table-column v-if="actionsWidth" fixed="right" class-name="operation-column" :label="t('common.actions')" :width="actionsWidth" :show-overflow-tooltip="false">
        <template #default="{ row, $index }"><RowActions v-if="$index >= 0"><slot name="actions" :row="row" /></RowActions></template>
      </el-table-column>
    </AdaptiveTable>
  </section>
  <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
</template>
