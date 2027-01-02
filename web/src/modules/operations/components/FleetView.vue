<script setup lang="ts">
import TableEmpty from '../../../components/TableEmpty.vue'
import { Button as TButton, Tag as TTag } from 'tdesign-vue-next'
import { TimeIcon as Clock } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { computed, ref, shallowRef } from 'vue'
import type { InstanceStatus, Performance, HealthReport } from '../../../types/v1.generated'
import { request } from '../../../utils/apiClient'
import { dateTime, fileSize } from '../../../utils/displayFormatters'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { t } from '../../configuration/composables/messageStore'
import { onPageVisit, useSnapshot } from '../../collaboration/composables/useActivity'
import MonitorStats from './MonitorStats.vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import AuditTrace from './AuditTrace.vue'
import { readable } from '../model/logPresentation'
import { useSessionStore } from '../../tenancy/composables/sessionStore'

const { busy, perform } = useRecordAction()
const session = useSessionStore()
const audit = ref<InstanceType<typeof AuditTrace>>()
const live = useSnapshot<{ status:string }>('/health/live')
const ready = useSnapshot<HealthReport>('/health/ready')
const alive = computed(() => !live.error.value && live.data.value?.status === 'Alive')
const available = computed(() => !ready.error.value && ready.data.value?.database && ready.data.value.redis)
const { data:nodes, load, error } = useSnapshot<InstanceStatus[]>('/ops/instances')
const performance = useSnapshot<Performance>('/ops/performance')
const detail = shallowRef<InstanceStatus>()
const { visible: tasks, pagination: taskPagination } = useLocalPagination(() => detail.value?.tasks, [detail])
function refresh() {
  return Promise.all([load(), performance.load(), live.load(), ready.load()])
}
onPageVisit(refresh)
defineExpose({ refresh })
function inspect(nodeId:string) {
  void perform(async () => { detail.value = await request<InstanceStatus>('/ops/instances/' + encodeURIComponent(nodeId)) })
}
function readings(item:Performance) {
  return [
    { label:t('wave.cpu'), value:String(item.cpuCount ?? '—'), note:item.overview?.machineName ?? '' },
    { label:t('wave.cpuTime'), value:item.processorSeconds == null ? '—' : item.processorSeconds.toFixed(2) + ' s' },
    { label:t('wave.threads'), value:String(item.threadCount ?? '—') },
    { label:t('wave.disk'), value:item.diskAvailableBytes == null ? '—' : fileSize(item.diskAvailableBytes) },
    { label:t('wave.pending'), value:String(item.pendingWorkItems ?? '—') },
    { label:t('wave.roundTrip'), value:item.databaseRoundTripMs == null ? '—' : item.databaseRoundTripMs.toFixed(2) + ' ms' },
  ]
}
const { visible, pagination } = useLocalPagination(() => nodes.value)
const { visible: queries, pagination: queryPagination } = useLocalPagination(() => performance.data.value?.slowQueries)
</script>
<template>
  <div class="toolbar">
    <t-tag variant="light-outline" :theme="alive ? 'success' : 'warning'">
      {{ t('wave.live') }} · {{ live.error.value || (live.data.value ? t(alive ? 'monitor.healthy' : 'monitor.unhealthy') : '—') }}
    </t-tag>
    <t-tag variant="light-outline" :theme="available ? 'success' : 'warning'">
      {{ t('wave.ready') }} · {{ ready.error.value || (ready.data.value ? t(available ? 'monitor.healthy' : 'monitor.unhealthy') : '—') }}
    </t-tag>
    <span v-if="ready.data.value && !ready.error.value">{{ t('monitor.database') }} · {{ t(ready.data.value.database ? 'monitor.healthy' : 'monitor.unhealthy') }}
      / Redis · {{ t(ready.data.value.redis ? 'monitor.healthy' : 'monitor.unhealthy') }}</span>
  </div>
  <ListQueryError :error="performance.error.value" retryable @retry="performance.load()" />
  <MonitorStats v-if="performance.data.value && !performance.error.value" :items="readings(performance.data.value)" />
  <section class="panel">
    <h3>{{ t('operations.instances.title') }}</h3>
    <ListQueryError :error="error" retryable @retry="load()" />
    <AdaptiveTable data-auto-height :data="visible" row-key="nodeId">
      <RecordColumn col-key="nodeId" :title="t('audit.instanceId')" min-width="172">
        <template #default="{row}">{{ readable(row.nodeId) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('common.status')" min-width="128"><template #default="{row}">
        <t-tag variant="light-outline" :theme="row.online ? 'success' : 'warning'">{{ t(row.online ? 'monitor.healthy' : 'monitor.unhealthy') }}</t-tag>
      </template></RecordColumn>
      <RecordColumn :title="t('operations.onlineUsers.lastSeenAt')" min-width="165"><template #default="{row}">{{ dateTime(row.lastSeenAt) }}</template></RecordColumn>
      <RecordColumn :title="t('monitor.tasks')"><template #default="{row}">{{ row.tasks?.length || row.taskIds?.length }}</template></RecordColumn>
      <RecordColumn fixed="right" class-name="operation-column" :ellipsis="false" width="78" :title="t('common.actions')"><template #default="{row}">
        <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="inspect(row.nodeId)" />
      </template></RecordColumn>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <section v-if="!performance.error.value" class="panel">
    <h3>{{ t('wave.slow') }}</h3>
    <TableEmpty v-if="!queries.length" />
    <AdaptiveTable v-else data-auto-height :data="queries" :empty-text="t('common.noRecords')">
      <RecordColumn :title="t('monitor.createdAt')" min-width="165"><template #default="{row}">{{ dateTime(row.occurredAt) }}</template></RecordColumn>
      <RecordColumn col-key="operation" :title="t('common.action')" min-width="200" />
      <RecordColumn col-key="durationMs" :title="t('monitor.duration')" />
      <RecordColumn :title="t('audit.traceId')" min-width="190"><template #default="{row}">{{ row.traceId || '—' }}</template></RecordColumn>
      <RecordColumn v-if="session.allowed('audit.view')" fixed="right" class-name="operation-column"
        :ellipsis="false" :title="t('common.actions')" width="78">
        <template #default="{row}">
          <TableActionIcon v-if="row.traceId" action="trace" :label="t('logs.correlate')" :disabled="audit?.busy" @click="audit?.trace(row.traceId)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination v-if="queries.length" jumper v-bind="queryPagination" />
  </section>
  <AuditTrace ref="audit" />
  <PageDialog v-if="detail" :model-value="true" :title="readable(detail.nodeId)" align-center width="min(680px,94vw)" @close="detail = undefined">
    <p>{{ t('operations.onlineUsers.lastSeenAt') }} · {{ dateTime(detail.lastSeenAt) }}</p>
    <MonitorStats v-if="detail.metrics" :items="readings(detail.metrics)" />
    <h3>{{ t('monitor.tasks') }}</h3>
    <AdaptiveTable :data="tasks" row-key="taskId" size="small" data-card-below="480">
      <RecordColumn :title="t('operations.task')" min-width="156">
        <template #default="{ row }">{{ readable(row.taskName) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('common.actions')" width="192" fixed="right" class-name="operation-column">
        <template #default="{ row }">
          <t-button theme="primary" variant="text" :disabled="!row.taskId" @click="$router.push({path:'/ops-tasks',query:{taskId:row.taskId,taskName:row.taskName || undefined,nodeId:detail?.nodeId}}); detail = undefined">
            <template #icon><Clock /></template>{{ t('operations.history.title') }}
          </t-button>
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination v-bind="taskPagination" />
  </PageDialog>
</template>
<style scoped>
.panel, .toolbar { margin-top:var(--gap) }
.panel > h3 { margin:12px; font-size:var(--td-font-size-body-medium) }
.t-tag,.t-button { white-space:normal; overflow-wrap:anywhere; height:auto }
.t-button { min-height:var(--td-comp-size-m) }
</style>
