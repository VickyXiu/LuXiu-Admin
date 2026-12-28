<script setup lang="ts">
import { Clock } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import TableEmpty from '../../components/TableEmpty.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { computed, ref, shallowRef } from 'vue'
import { ElButton, ElTag, ElTableColumn } from 'element-plus'
import type { InstanceStatus, Performance, HealthReport } from '../../types/v1.generated'
import { request } from '../../utils/apiClient'
import { dateTime, fileSize } from '../../utils/displayFormatters'
import { useRecordAction } from '../../hooks/useRecordAction'
import { t } from '../localization/messages'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import MonitorStats from './components/MonitorStats.vue'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import AuditTrace from './AuditTrace.vue'
import { readable } from './logPresentation'
import { useSessionStore } from '../identity/stores/sessionStore'

const { busy, perform } = useRecordAction()
const session = useSessionStore()
const audit = ref<InstanceType<typeof AuditTrace>>()
const live = useSnapshot<{ status:string }>('/health/live')
const ready = useSnapshot<HealthReport>('/health/ready')
const { data:nodes, load, error } = useSnapshot<InstanceStatus[]>('/ops/instances')
const performance = useSnapshot<Performance>('/ops/performance')
const detail = shallowRef<InstanceStatus>()
const tasks = computed(() => detail.value?.tasks?.length ? detail.value.tasks :
  detail.value?.taskIds?.map(taskId => ({taskId, taskName:''})) ?? [])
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
    <el-tag :type="!live.error.value && live.data.value?.status === 'Alive' ? 'success' : 'warning'">
      {{ t('wave.live') }} · {{ live.error.value || live.data.value?.status || '—' }}
    </el-tag>
    <el-tag :type="!ready.error.value && ready.data.value?.database && ready.data.value.redis ? 'success' : 'warning'">
      {{ t('wave.ready') }} · {{ ready.error.value || ready.data.value?.status || '—' }}
    </el-tag>
    <span v-if="ready.data.value && !ready.error.value">DB · {{ t(ready.data.value.database ? 'monitor.healthy' : 'monitor.unhealthy') }}
      / Redis · {{ t(ready.data.value.redis ? 'monitor.healthy' : 'monitor.unhealthy') }}</span>
  </div>
  <ListQueryError :error="performance.error.value" retryable @retry="performance.load()" />
  <MonitorStats v-if="performance.data.value && !performance.error.value" :items="readings(performance.data.value)" />
  <section class="panel">
    <h3>{{ t('operations.instances.title') }}</h3>
    <ListQueryError :error="error" retryable @retry="load()" />
    <AdaptiveTable data-auto-height :data="visible" row-key="nodeId">
      <el-table-column prop="nodeId" :label="t('audit.instanceId')" min-width="172">
        <template #default="{row}">{{ readable(row.nodeId) }}</template>
      </el-table-column>
      <el-table-column :label="t('common.status')"><template #default="{row}">
        <el-tag :type="row.online ? 'success' : 'warning'">{{ t(row.online ? 'monitor.healthy' : 'monitor.unhealthy') }}</el-tag>
      </template></el-table-column>
      <el-table-column :label="t('operations.onlineUsers.lastSeenAt')" min-width="165"><template #default="{row}">{{ dateTime(row.lastSeenAt) }}</template></el-table-column>
      <el-table-column :label="t('monitor.tasks')"><template #default="{row}">{{ row.tasks?.length || row.taskIds?.length }}</template></el-table-column>
      <el-table-column fixed="right" class-name="operation-column" :show-overflow-tooltip="false" width="78" :label="t('common.actions')"><template #default="{row}">
        <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="inspect(row.nodeId)" />
      </template></el-table-column>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
  </section>
  <section v-if="!performance.error.value" class="panel">
    <h3>{{ t('wave.slow') }}</h3>
    <AdaptiveTable data-stacked :data="queries" :empty-text="t('common.noRecords')">
      <el-table-column :label="t('monitor.createdAt')" min-width="165"><template #default="{row}">{{ dateTime(row.occurredAt) }}</template></el-table-column>
      <el-table-column prop="operation" :label="t('common.action')" min-width="200" />
      <el-table-column prop="durationMs" :label="t('monitor.duration')" />
      <el-table-column :label="t('audit.traceId')" min-width="190"><template #default="{row}">{{ row.traceId || '—' }}</template></el-table-column>
      <el-table-column v-if="session.allowed('audit.view')" fixed="right" class-name="operation-column"
        :show-overflow-tooltip="false" :label="t('common.actions')" width="78">
        <template #default="{row}">
          <TableActionIcon v-if="row.traceId" action="trace" :label="t('logs.correlate')" :disabled="audit?.busy" @click="audit?.trace(row.traceId)" />
        </template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination jumper v-bind="queryPagination" />
  </section>
  <AuditTrace ref="audit" />
  <PageDialog v-if="detail" :model-value="true" :title="readable(detail.nodeId)" append-to-body align-center width="min(680px,94vw)" @close="detail = undefined">
    <p>{{ t('operations.onlineUsers.lastSeenAt') }} · {{ dateTime(detail.lastSeenAt) }}</p>
    <MonitorStats v-if="detail.metrics" :items="readings(detail.metrics)" />
    <h3>{{ t('monitor.tasks') }}</h3>
    <TableEmpty v-if="!tasks.length" />
    <p v-for="(task,index) in tasks" :key="task.taskId">
      <el-button :icon="Clock" link type="primary" @click="$router.push({path:'/ops-tasks',query:{taskId:task.taskId,taskName:task.taskName || undefined,nodeId:detail.nodeId}}); detail = undefined">{{ task.taskName ? readable(task.taskName) : t('monitor.tasks') + ' ' + (index+1) }} · {{ t('operations.history.title') }}</el-button>
    </p>
  </PageDialog>
</template>
<style scoped>
.panel, .toolbar { margin-top:var(--gap) }
h3 { margin:12px; font-size:14px }
.el-tag,.el-button { white-space:normal; overflow-wrap:anywhere; height:auto; min-height:24px }
</style>
