<script setup lang="ts">
import { RefreshIcon as RefreshRight, SearchIcon as Search } from 'tdesign-icons-vue-next'
import { ref, shallowRef, watch } from 'vue'
import { Button as TButton } from 'tdesign-vue-next'
import { usePaginatedQuery } from '../hooks/usePaginatedQuery'
import { useTableTools } from '../hooks/useTableTools'
import { onPageVisit } from '../modules/collaboration/composables/useActivity'
import { t } from '../modules/configuration/composables/messageStore'
import type { Row } from '../utils/apiClient'
import { dateTime } from '../utils/displayFormatters'
import RowActions from './RowActions'
import AdaptiveTable, { RecordColumn } from './AdaptiveTable'
import ClearableInput from './ClearableInput.vue'
import ListPagination from './ListPagination.vue'
import ListQueryError from './ListQueryError.vue'
import PageHeader from './PageHeader.vue'
import FilterToolbar from './FilterToolbar.vue'
import SysDict from './SysDict.vue'
import TableRightToolbar from './TableRightToolbar.vue'

const props = defineProps<{
  title: string; intro?: string; path: string; labels: Record<string,string>; rowKey?: string
  initialFilters?: Row; actionsWidth?: number; widths?: Record<string, number>
  defaultHidden?: string[]; wrapColumns?: string[]; fixedFilters?: Row; hideKeyword?: boolean; columnKey?: string
}>()
const keys = Object.keys(props.labels)
const dense = keys.length >= 10
const timeField = (key: string) => /At$|Time$/.test(key)
function fixedWidth(key: string) {
  if (props.wrapColumns?.includes(key)) return props.widths?.[key]
  if (!dense && timeField(key)) return 158
  if (key === 'statusCode') return 74
  if (key === 'durationMs') return 84
  if (key === 'status') return props.widths?.status ?? 128
  if (key === 'reused') return 88
  if (['level','lastStatus','lifecycle','hasSecret'].includes(key)) return props.widths?.[key] ?? 136
  if (['source','paperSize','orientation'].includes(key)) return dense ? 65 : 82
  if (['attempt','batchCount','logType','httpMethod'].includes(key)) return 72
}
function minimum(key: string, first: boolean) {
  if (props.widths?.[key]) return props.widths[key]
  if (['traceId','appKey','requestPath','endpoint','lastMessage','detail','message','exceptionType','description'].includes(key)) return 168
  if (['scope','resource','instanceId','operatorAccount','action','nodeId','cronExpression'].includes(key)) return 128
  if (dense) return timeField(key) ? 150 : first ? 112 : 82
  return first ? 136 : 94
}
const tools = useTableTools(props.columnKey ?? props.path, Object.fromEntries(Object.entries(props.labels).slice(1)), undefined, props.defaultHidden)
const filters = ref<Row>({ ...props.initialFilters })
const scrollRegion = ref<HTMLElement>()
// 手机列表底部也可以从页头展开查询，展开后让筛选项回到视口。
watch(() => tools.showFilters, visible => {
  if (visible && scrollRegion.value) scrollRegion.value.scrollTop = 0
}, { flush: 'post' })
const submitted = shallowRef<Row>({ ...props.initialFilters })
const { rows, page, size, total, loading, error, retryable, emptyText, load, changeSize, retry } =
  usePaginatedQuery(() => props.path, () => ({ ...submitted.value, ...props.fixedFilters }))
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
  <PageHeader :title="t(title)" :intro="intro">
    <template v-if="$slots.tabs" #tabs><slot name="tabs" /></template>
    <template #actions>
      <slot name="header" :filters="submitted" :loading="loading" />
      <TableRightToolbar :tools="tools" :loading="loading" @refresh="load()" />
    </template>
  </PageHeader>
  <div ref="scrollRegion" class="paged-records" data-scroll-region>
    <slot name="feedback" />
    <FilterToolbar :expanded="tools.showFilters" @search="search">
      <ClearableInput v-if="!hideKeyword" v-model="filters.keyword" :placeholder="t('space.search')" :aria-label="t('space.search')" />
      <slot name="filters" :filters="filters" />
      <div class="inline-actions filter-actions">
        <t-button theme="primary" type="submit"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
        <t-button theme="default" variant="outline" @click="reset"><template #icon><RefreshRight /></template>{{ t('common.reset') }}</t-button>
      </div>
      <template v-if="$slots['toolbar-actions']" #actions>
        <slot name="toolbar-actions" :filters="submitted" :loading="loading" />
      </template>
    </FilterToolbar>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <section class="panel">
      <AdaptiveTable :class="{ 'dense-records': dense }" :loading="loading" :data="rows" :row-key="rowKey || 'id'" :empty-text="emptyText" data-card-below="780">
        <template v-for="(key, i) in [keys[0], ...tools.visibleIds]" :key="key">
          <RecordColumn :title="t(labels[key])" :col-key="key" :ellipsis="key !== 'status' && !wrapColumns?.includes(key)"
            :width="fixedWidth(key)" :min-width="minimum(key, i === 0)"
            :class-name="/^(code|appKey|traceId|requestPath|endpoint|scope|tableName)$/.test(key) ? 'mono' : ''">
            <template #default="{ row, rowIndex }">
              <slot v-if="rowIndex >= 0" :name="key" :row="row" :loading="loading">
                <template v-if="row[key] == null || (typeof row[key] === 'string' && !row[key].trim())">—</template>
                <SysDict v-else-if="key === 'status'" code="common_status" :model-value="row.status" />
                <template v-else-if="timeField(key)">{{ dateTime(row[key]) }}</template>
                <template v-else>{{ row[key] }}</template>
              </slot>
            </template>
          </RecordColumn>
        </template>
        <RecordColumn v-if="actionsWidth" fixed="right" class-name="operation-column" :title="t('common.actions')" :width="actionsWidth" :ellipsis="false">
          <template #default="{ row, rowIndex }"><RowActions v-if="rowIndex >= 0"><slot name="actions" :row="row" /></RowActions></template>
        </RecordColumn>
      </AdaptiveTable>
    </section>
  </div>
  <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
</template>
