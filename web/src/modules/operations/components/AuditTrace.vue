<script setup lang="ts">
import SysDict from '../../../components/SysDict.vue'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ListPagination from '../../../components/ListPagination.vue'
import { Tabs as TTabs, TabPanel as TTabPanel } from 'tdesign-vue-next'
import TaskResult from './TaskResult.vue'
import { computed, onDeactivated, ref, shallowRef } from 'vue'
import { actionLabel, logLabel, readable, requestTarget, resourceLabel, sourceLabel, taskLabel } from '../model/logPresentation'
import TaskMessage from './TaskMessage.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { AuditTrail } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { request } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { useSessionStore } from '../../tenancy/composables/sessionStore'

const session = useSessionStore()
const { busy, perform } = useRecordAction()
const detail = shallowRef<AuditTrail & { traceId:string; source:string }>()
const section = ref('logs')
const logs = computed(() => [
  ...(detail.value?.logs ?? []).map(log => ({ ...log, kind:log.logType, key:'audit-' + log.id })),
  ...(session.allowed('openapi.view') ? detail.value?.calls ?? [] : [])
    .map(call => ({ ...call, kind:'calls', key:'call-' + call.id })),
])
const tasks = computed(() => session.allowed('ops.view') ? detail.value?.tasks ?? [] : [])
const { visible: rows, pagination } = useLocalPagination(() => logs.value, [detail])
const { visible: executions, pagination: taskPagination } = useLocalPagination(() => tasks.value, [detail])
const labels:Record<string,string> = { LOGIN:'audit.login.title', OPERATION:'audit.operations.title', RUNTIME:'audit.runtime.title', calls:'openapi.callRecords.title' }
let revision = 0
onDeactivated(() => { revision++; detail.value = undefined })
function trace(id: string, source = 'ALL') {
  if (busy.value) return
  if (!session.allowed('audit.view')) return
  const current = ++revision
  void perform(async () => {
    const path = '/audit/correlations/' + encodeURIComponent(id)
    const related = source === 'ALL' ? await request<AuditTrail>(path) : await request<AuditTrail>(path,{query:{source}})
    if (current !== revision) return
    if (detail.value?.traceId !== id || !related.tasks?.length) section.value = 'logs'
    detail.value = { ...related, traceId:id, source }
  })
}
defineExpose({ trace, busy })
</script>
<template>
  <PageDialog v-if="detail" :model-value="true" :title="t('operations.correlations.title')" append-to-body align-center width="min(1280px,96vw)" @close="detail = undefined">
    <div class="flex min-w-0 flex-wrap items-center justify-between gap-2">
      <p class="min-w-0 wrap-anywhere">{{ t('audit.traceId') }} · <code>{{ detail.traceId }}</code></p>
      <SysDict mode="select" code="log_source" class="max-w-full sm:max-w-48" :model-value="detail.source" :disabled="busy" :aria-label="t('audit.source')"
        @change="trace(detail.traceId,String($event))" />
    </div>
    <t-tabs class="tabs-nav-only" v-if="tasks.length" v-model="section">
      <t-tab-panel value="logs" :label="t('monitor.audit') + ' · ' + logs.length" />
      <t-tab-panel value="tasks" :label="t('operations.history.title') + ' · ' + tasks.length" />
    </t-tabs>
    <template v-if="section === 'logs' || !tasks.length">
      <AdaptiveTable class="related-logs" :data="rows" row-key="key" size="small" :loading="busy">
        <RecordColumn :title="t('audit.logType')" min-width="136">
          <template #default="{ row }">{{ t(labels[row.kind] || 'monitor.audit') }}</template>
        </RecordColumn>
        <RecordColumn :title="t('common.time')" min-width="172">
          <template #default="{ row }">{{ dateTime(row.kind === 'calls' ? row.calledAt : row.createdAt) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('openapi.methodPath')" min-width="192" :ellipsis="false">
          <template #default="{ row }">{{ requestTarget(row.httpMethod, row.kind === 'calls' ? row.endpoint : row.requestPath) || '—' }}</template>
        </RecordColumn>
        <RecordColumn :title="t('monitor.statusCode')" width="108">
          <template #default="{ row }">{{ row.statusCode ?? '—' }}</template>
        </RecordColumn>
        <RecordColumn :title="t('operations.duration')" min-width="96">
          <template #default="{ row }">{{ row.durationMs == null ? '—' : row.durationMs + ' ms' }}</template>
        </RecordColumn>
        <RecordColumn :title="t('audit.source')" min-width="104">
          <template #default="{ row }">{{ sourceLabel(row.source) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('space.tenant')" min-width="144">
          <template #default="{ row }">{{ readable(row.tenantName) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('audit.actor')" min-width="140">
          <template #default="{ row }">{{ readable(row.kind === 'calls' ? row.appKey : row.operatorAccount) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('audit.actionType')" min-width="156">
          <template #default="{ row }">
            <span class="log-action">{{ actionLabel(row.action,row.resource) }}</span>
          </template>
        </RecordColumn>
        <RecordColumn :title="t('wave.resource')" min-width="140">
          <template #default="{ row }">
            <span class="log-resource">{{ resourceLabel(row.resource) }}</span>
          </template>
        </RecordColumn>
        <RecordColumn :title="t('audit.ip')" min-width="128">
          <template #default="{ row }">{{ readable(row.ip) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('operations.summary')" min-width="220">
          <template #default="{ row }">{{ logLabel(row.detail) }}</template>
        </RecordColumn>
      </AdaptiveTable>
      <ListPagination v-bind="pagination" />
    </template>
    <template v-else>
      <AdaptiveTable class="related-tasks" :data="executions" size="small" :loading="busy">
        <RecordColumn :title="t('operations.task')" min-width="180">
          <template #default="{ row }">{{ taskLabel(row.taskCode) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('common.result')" min-width="112">
          <template #default="{ row }">
            <TaskResult :status="row.status" />
          </template>
        </RecordColumn>
        <RecordColumn :title="t('operations.executionInstance')" min-width="160">
          <template #default="{ row }">{{ readable(row.nodeId) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('operations.summary')" min-width="212">
          <template #default="{ row }">
            <TaskMessage :message="row.message" />
          </template>
        </RecordColumn>
        <RecordColumn :title="t('operations.startedAt')" min-width="172">
          <template #default="{ row }">{{ dateTime(row.startedAt) }}</template>
        </RecordColumn>
        <RecordColumn :title="t('operations.duration')" min-width="104">
          <template #default="{ row }">{{ row.durationMs == null ? '—' : row.durationMs + ' ms' }}</template>
        </RecordColumn>
      </AdaptiveTable>
      <ListPagination v-bind="taskPagination" />
    </template>
  </PageDialog>
</template>
