<script setup lang="ts">
import { PageDialog } from '../../components/PageOverlays'
import TableEmpty from '../../components/TableEmpty.vue'
import { onDeactivated, shallowRef } from 'vue'
import { ElOption } from 'element-plus'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { actionLabel, logLabel, logParts, readable, requestTarget, resourceLabel, sources, sourceLabel, taskLabel } from './logPresentation'
import TaskMessage from './TaskMessage.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import type { AuditTrail } from '../../types/v1.generated'
import { t } from '../localization/messages'
import { request, type Row } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { useSessionStore } from '../identity/stores/sessionStore'

const session = useSessionStore()
const { busy, perform } = useRecordAction()
const detail = shallowRef<Row>()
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
    if (current === revision) detail.value = { ...related, traceId:id, source }
  })
}
defineExpose({ trace, busy })
</script>
<template>
  <PageDialog v-if="detail" :model-value="true" :title="t('operations.correlations.title')" append-to-body align-center width="min(820px,96vw)" @close="detail = undefined">
    <p>{{ t('audit.traceId') }} · <code>{{ detail.traceId }}</code></p>
    <AdaptiveSelect :model-value="detail.source" :disabled="busy" :aria-label="t('audit.source')" @change="trace(detail.traceId,$event)">
      <el-option v-for="(label,value) in sources" :key="value" :value="value" :label="t(label)" />
    </AdaptiveSelect>
    <section v-for="(rows,key) in { ...(detail.groups || { logs:detail.logs }), ...(session.allowed('openapi.view') ? { calls:detail.calls } : {}) }" :key="key">
      <h3>{{ t(labels[key] || 'monitor.audit') }} · {{ rows?.length || 0 }}</h3>
      <TableEmpty v-if="!rows?.length" />
      <article v-for="log in rows" :key="log.id">
        <strong>{{ logParts(log.statusCode, requestTarget(log.httpMethod, log.requestPath?.trim() || log.endpoint)) }}</strong>
        <p>{{ logParts(dateTime(log.createdAt || log.calledAt), log.durationMs == null ? '' : log.durationMs + ' ms',
          log.ip, log.source?.trim() ? sourceLabel(log.source) : '') }}</p>
        <p v-if="key !== 'calls'">{{ t('space.tenant') }} · {{ readable(log.tenantName) }}</p>
        <div class="log-subject">
          <span>{{ readable(log.operatorAccount || log.appKey) }}</span>
          <template v-if="log.action"> · <span class="log-action">{{ actionLabel(log.action, log.resource) }}</span></template>
          <template v-if="log.resource"> · <span class="log-resource">{{ resourceLabel(log.resource) }}</span></template>
        </div>
        <p v-if="log.detail">{{ logLabel(log.detail) }}</p>
      </article>
    </section>
    <section v-if="session.allowed('ops.view') && detail.tasks?.length">
      <h3>{{ t('operations.history.title') }}</h3>
      <article v-for="task in detail.tasks" :key="task.id">
        <b>{{ taskLabel(task.taskCode) }} · {{ logLabel(task.status) }}</b>
        <p>{{ logParts(dateTime(task.startedAt), task.nodeId ? readable(task.nodeId) : '', task.durationMs == null ? '' : task.durationMs + ' ms') }}</p>
        <TaskMessage v-if="task.message" :message="task.message" />
      </article>
    </section>
  </PageDialog>
</template>
<style scoped>
code, article { overflow-wrap:anywhere; white-space:normal }
article { padding:12px; margin-bottom:10px; border:1px solid var(--border); border-radius:8px }
article p { margin:6px 0; color:var(--muted) }
</style>
