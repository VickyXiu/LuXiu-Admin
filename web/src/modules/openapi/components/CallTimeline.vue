<script setup lang="ts">
import BooleanTag from '../../../components/BooleanTag.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { onMounted } from 'vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import type { OpenApiCallLog, OpenCallItem } from '../../../types/v1.generated'
import { dateTime, relationName } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'

const props = defineProps<{ id:string; items?:boolean; busy?:boolean; canTrace?:boolean }>()
defineEmits<{inspect:[id:string]; trace:[id:string]}>()
const path = '/open-api/calls/' + encodeURIComponent(props.id) + (props.items ? '/items' : '/attempts')
const { rows, page, size, total, emptyText, error, load, changeSize, retry, retryable, loading } =
  usePaginatedQuery<OpenCallItem | OpenApiCallLog>(() => path, () => ({ sortOrder:'asc' }))
onMounted(() => load())
</script>
<template>
  <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
  <AdaptiveTable :loading="loading" :data="rows" row-key="id" :empty-text="emptyText" data-card-below="650">
    <template v-if="items">
      <RecordColumn col-key="itemNo" :title="t('wave.itemNo')" width="100" />
      <RecordColumn :title="t('wave.resource')" min-width="175">
        <template #default="{row}">{{ [row.resourceType?.trim(), relationName(row.resourceId,row.resourceName) || '—'].filter(Boolean).join(' · ') }}</template>
      </RecordColumn>
    </template>
    <template v-else>
      <RecordColumn col-key="attempt" :title="t('wave.attempt')" width="90" />
      <RecordColumn col-key="calledAt" :title="t('monitor.calledAt')" min-width="162">
        <template #default="{row}">{{ dateTime(row.calledAt) }}</template>
      </RecordColumn>
      <RecordColumn col-key="reused" :title="t('wave.reused')" width="90">
        <template #default="{row}"><BooleanTag :value="row.reused" /></template>
      </RecordColumn>
    </template>
    <RecordColumn col-key="statusCode" :title="t('monitor.statusCode')" width="105" />
    <RecordColumn col-key="errorCode" :title="t('openapi.errorCode')" min-width="120">
      <template #default="{row}">{{ t('error.'+row.errorCode, {}, '—') }}</template>
    </RecordColumn>
    <RecordColumn v-if="!items" col-key="traceId" :title="t('audit.traceId')" min-width="185" />
    <RecordColumn v-if="!items" fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')" :width="canTrace ? 90 : 78">
      <template #default="{row}">
        <TableActionIcon action="detail" :label="t(row.attempt === 1 ? 'openapi.original' : 'common.detail')" :disabled="busy || row.id === id" @click="$emit('inspect',row.id)" />
        <TableActionIcon v-if="canTrace && row.traceId" action="trace" :label="t('logs.correlate')" @click="$emit('trace',row.traceId)" />
      </template>
    </RecordColumn>
  </AdaptiveTable>
  <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
</template>
