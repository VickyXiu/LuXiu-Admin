<script setup lang="ts">
import TableActionIcon from '../../components/TableActionIcon.vue'
import { onMounted } from 'vue'
import { ElTableColumn, ElLoadingDirective as vLoading } from 'element-plus'
import AdaptiveTable from '../../components/AdaptiveTable'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import type { OpenApiCallLog, OpenCallItem } from '../../types/v1.generated'
import { dateTime } from '../../utils/displayFormatters'
import { t } from '../localization/messages'

const props = defineProps<{ id:string; items?:boolean; busy?:boolean; canTrace?:boolean }>()
defineEmits<{inspect:[id:string]; trace:[id:string]}>()
const path = '/open-api/calls/' + encodeURIComponent(props.id) + (props.items ? '/items' : '/attempts')
const { rows, page, size, total, emptyText, error, load, changeSize, retry, retryable, loading } =
  usePaginatedQuery<OpenCallItem | OpenApiCallLog>(null, () => path, () => ({ sortOrder:'asc' }))
onMounted(() => load())
</script>
<template>
  <h3>{{ t(items ? 'openapi.batch' : 'wave.attemptHistory') }}</h3>
  <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
  <AdaptiveTable v-loading="loading" :data="rows" row-key="id" :empty-text="emptyText" data-card-below="650">
    <template v-if="items">
      <el-table-column prop="itemNo" :label="t('wave.itemNo')" width="100" />
      <el-table-column prop="resourceId" :label="t('openapi.objectId')" min-width="175" />
    </template>
    <template v-else>
      <el-table-column prop="attempt" :label="t('wave.attempt')" width="90" />
      <el-table-column prop="calledAt" :label="t('monitor.calledAt')" min-width="162">
        <template #default="{row}">{{ dateTime(row.calledAt) }}</template>
      </el-table-column>
      <el-table-column prop="reused" :label="t('wave.reused')" width="90">
        <template #default="{row}">{{ row.reused == null ? '—' : t(row.reused ? 'common.yes' : 'common.no') }}</template>
      </el-table-column>
    </template>
    <el-table-column prop="statusCode" :label="t('monitor.statusCode')" width="105" />
    <el-table-column prop="errorCode" :label="t('openapi.errorCode')" min-width="120" />
    <el-table-column v-if="!items" prop="traceId" :label="t('audit.traceId')" min-width="185" />
    <el-table-column v-if="!items" fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')" :width="canTrace ? 90 : 78">
      <template #default="{row}">
        <TableActionIcon action="detail" :label="t(row.attempt === 1 ? 'openapi.original' : 'common.detail')" :disabled="busy || row.id === id" @click="$emit('inspect',row.id)" />
        <TableActionIcon v-if="canTrace && row.traceId" action="trace" :label="t('logs.correlate')" @click="$emit('trace',row.traceId)" />
      </template>
    </el-table-column>
  </AdaptiveTable>
  <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
</template>
