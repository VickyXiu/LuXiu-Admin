<script setup lang="ts">
import { Tag as TTag, Button as TButton, MessagePlugin } from 'tdesign-vue-next'
import LogTimeFilter from './LogTimeFilter.vue'
import SysDict from '../../../components/SysDict.vue'
import TaskMessage from './TaskMessage.vue'
import TaskResult from './TaskResult.vue'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { onMounted, ref } from 'vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request, type Row } from '../../../utils/apiClient'
import { logLabel, logLevelTheme, readable, sourceLabel, taskLabel } from '../model/logPresentation'
import { retryCandidate } from '../model/taskSchedule'
import ClearableInput from '../../../components/ClearableInput.vue'
import type { AuditLog, ScheduledTaskLog } from '../../../types/v1.generated'
import { RefreshIcon as Refresh, SearchIcon as Search } from 'tdesign-icons-vue-next'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { dateTime } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import AuditTrace from './AuditTrace.vue'

const props = defineProps<{ id: string; name: string; nodeId?:string; disabled?:boolean }>()
const emit = defineEmits<{ close: []; changed:[] }>()
const filters = ref<Row>(props.nodeId ? { nodeId:props.nodeId } : {})
const applied = ref({ ...filters.value })
const root = '/ops/tasks/' + encodeURIComponent(props.id) + '/logs'
const { busy, perform } = useRecordAction()
const detail = ref<ScheduledTaskLog>()
const replay = ref<AuditLog[]>([])
const { visible: events, pagination } = useLocalPagination(() => replay.value, [detail])
function search() {
  applied.value = { ...filters.value }
  void load(1)
}
function inspect(id:string) {
  void perform(async () => {
    const path = root + '/' + encodeURIComponent(id)
    const [entry, timeline] = await Promise.all([request<ScheduledTaskLog>(path), request<AuditLog[]>(path + '/replay')])
    replay.value = timeline
    detail.value = entry
  })
}
function retryOnce(entry:ScheduledTaskLog) {
  if (props.disabled || !session.allowed('ops.manage') || !retryCandidate(entry)) return
  void perform(async () => {
    const result = await request(root + '/' + entry.id + '/retry', { method:'POST' })
    MessagePlugin.info(logLabel(result.lastMessage || result.lastStatus))
    detail.value = undefined
    emit('changed')
    await load()
  }, t('wave.retryConfirm',{node:readable(entry.nodeId)}))
}
const session = useSessionStore()
const audit = ref<InstanceType<typeof AuditTrace>>()
const { rows, page, size, total, loading, error, retryable, emptyText, load, changeSize, retry } =
  usePaginatedQuery<ScheduledTaskLog>(() => root, () => applied.value)
const filterCodes = { source:'log_source', triggerType:'task_trigger_type', result:'task_result' }
const filterLabels = { source:'audit.source', triggerType:'wave.trigger', result:'wave.outcome' }
function triggerLabel(value?: string | null) {
  const label = session.dicts.task_trigger_type?.find(item => item.value === value)?.label?.trim()
  if (label) return label
  if (value === 'SCHEDULED') return t('operations.triggerScheduled')
  return value === 'MANUAL' || value === 'MANUAL_RETRY' ? logLabel(value) : '—'
}
onMounted(() => load())
</script>

<template>
  <PageDialog :model-value="true" :title="[t('operations.history.title'),name && readable(name)].filter(Boolean).join(' · ')"
    align-center width="min(1320px,96vw)" @close="$emit('close')">
    <form class="toolbar" @submit.prevent="search">
      <div class="grid w-full min-w-0 grid-cols-2 gap-2 md:grid-cols-5">
        <ClearableInput v-model="filters.keyword" :placeholder="t('space.search')" :aria-label="t('space.search')" />
        <ClearableInput v-model="filters.nodeId" :placeholder="t('audit.instanceId')" :aria-label="t('audit.instanceId')" />
        <SysDict v-for="(code,key) in filterCodes" :key="key" mode="select" :code="code" v-model="filters[key]" clearable
          :placeholder="t(filterLabels[key])" :aria-label="t(filterLabels[key])" />
      </div>
      <div class="history-range grid w-full min-w-0 grid-cols-1 gap-2 md:grid-cols-[1fr_1fr_auto]">
        <LogTimeFilter v-for="key in ['from','to']" :key="key" v-model="filters[key]" :label="'monitor.' + key" />
        <div class="inline-flex min-w-0 flex-wrap justify-end gap-1">
          <t-button theme="primary" type="submit"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
          <t-button theme="default" variant="outline" :loading="loading" @click="load()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
        </div>
      </div>
    </form>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable class="task-runs" data-card-below="1184" :data="rows" :loading="loading" :empty-text="emptyText" size="small">
      <RecordColumn :title="t('common.result')" width="136">
        <template #default="{ row }">
          <TaskResult :status="row.status" />
        </template>
      </RecordColumn>
      <RecordColumn :title="t('wave.trigger')" width="100">
        <template #default="{ row }">{{ triggerLabel(row.triggerType) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('audit.source')" width="88">
        <template #default="{ row }">{{ sourceLabel(row.source) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('operations.executionInstance')" width="220" :ellipsis="false">
        <template #default="{ row }"><span class="wrap-anywhere">{{ readable(row.nodeId) }}</span></template>
      </RecordColumn>
      <RecordColumn :title="t('operations.summary')" min-width="160">
        <template #default="{ row }">
          <TaskMessage :message="row.message" />
        </template>
      </RecordColumn>
      <RecordColumn :title="t('audit.traceId')" width="192" :ellipsis="false">
        <template #default="{ row }">
          <code class="whitespace-normal wrap-anywhere">{{ row.traceId?.trim() || '—' }}</code>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('operations.startedAt')" width="180" :ellipsis="false">
        <template #default="{ row }">{{ dateTime(row.startedAt) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('operations.duration')" width="92">
        <template #default="{ row }">{{ row.durationMs == null ? '—' : row.durationMs + ' ms' }}</template>
      </RecordColumn>
      <RecordColumn :title="t('common.actions')" width="108" fixed="right" class-name="operation-column">
        <template #default="{ row }">
          <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy || !row.id" @click="inspect(row.id)" />
          <TableActionIcon v-if="session.allowed('audit.view')" action="trace" :label="t('logs.correlate')"
            :disabled="!row.traceId || audit?.busy" @click="audit?.trace(row.traceId)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <PageDialog v-if="detail" :model-value="true" :title="t('common.detail')" align-center width="min(1040px,96vw)" @close="detail = undefined">
      <section class="run-detail grid min-w-0 gap-1 wrap-anywhere">
        <b>{{ taskLabel(detail.taskCode, name) }} · <TaskResult :status="detail.status" /> · {{ triggerLabel(detail.triggerType) }} · {{ readable(detail.nodeId) }}</b>
        <p>{{ t('common.source') }} · {{ sourceLabel(detail.source) }}</p>
        <p>{{ t('space.tenant') }} · {{ readable(detail.tenantName) }}</p>
        <p>{{ dateTime(detail.startedAt) }} → {{ dateTime(detail.finishedAt) }} · {{ detail.durationMs == null ? '—' : detail.durationMs + ' ms' }}</p>
        <p v-if="detail.traceId">{{ t('audit.traceId') }} · <code>{{ detail.traceId }}</code></p>
        <TaskMessage :message="detail.message" :status="detail.status" detailed />
        <p v-if="detail.retriedById">{{ t('error.TASK_ALREADY_RETRIED') }}</p>
        <t-button v-if="session.allowed('ops.manage') && retryCandidate(detail)" class="justify-self-start" theme="primary"
          variant="outline" :disabled="disabled || busy" @click="retryOnce(detail)">
          <template #icon><Refresh /></template>{{ t('wave.retry') }}
        </t-button>
      </section>
      <h3>{{ t('wave.replay') }}</h3>
      <AdaptiveTable class="replay-events" :data="events" size="small">
        <RecordColumn :title="t('common.time')" min-width="176">
          <template #default="{ row }">{{ dateTime(row.createdAt) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('monitor.level')" min-width="128">
          <template #default="{ row }"><t-tag variant="light-outline" v-if="row.level" :theme="logLevelTheme(row.level)" data-tone="info">{{ logLabel(row.level) }}</t-tag><template v-else>—</template></template>
        </RecordColumn>
        <RecordColumn :title="t('audit.instanceId')" width="216" :ellipsis="false">
          <template #default="{ row }"><span class="whitespace-normal wrap-anywhere">{{ readable(row.instanceId) }}</span></template>
        </RecordColumn>
        <RecordColumn :title="t('wave.trigger')" min-width="120">
          <template #default="{ row }">{{ triggerLabel(row.action) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('operations.task')" min-width="180">
          <template #default="{ row }">{{ taskLabel(row.resource, row.resource === detail?.taskCode ? name : undefined) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('common.result')" min-width="128">
          <template #default="{ row }">
            <TaskResult :status="row.detail" />
          </template>
        </RecordColumn>
      </AdaptiveTable>
      <ListPagination v-bind="pagination" />
    </PageDialog>
    <AuditTrace ref="audit" />
  </PageDialog>
</template>

<style scoped>
.run-detail :deep(.t-tag) { justify-self:start }
.history-range :deep(.t-date-picker) { inline-size:100%; min-inline-size:0 }
</style>
