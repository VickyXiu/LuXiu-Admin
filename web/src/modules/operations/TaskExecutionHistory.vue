<script setup lang="ts">
import TaskMessage from './TaskMessage.vue'
import TaskResult from './TaskResult.vue'
import { PageDialog } from '../../components/PageOverlays'
import TableEmpty from '../../components/TableEmpty.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { onMounted, ref } from 'vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import { request, type Row } from '../../utils/apiClient'
import { logLabel, readable, sources, sourceLabel, taskLabel } from './logPresentation'
import { retryCandidate } from './taskSchedule'
import ClearableInput from '../../components/ClearableInput.vue'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import type { AuditLog, ScheduledTaskLog } from '../../types/v1.generated'
import { ElOption, ElMessage, ElDatePicker, ElButton, ElTag } from 'element-plus'
import { Refresh, Search } from '@element-plus/icons-vue'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { useSessionStore } from '../identity/stores/sessionStore'
import { dateTime } from '../../utils/displayFormatters'
import { t } from '../localization/messages'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import AuditTrace from './AuditTrace.vue'

const props = defineProps<{ id: string; name: string; nodeId?:string; disabled?:boolean }>()
const emit = defineEmits<{ close: []; changed:[] }>()
const filters = ref<Row>(props.nodeId ? { nodeId:props.nodeId } : {})
const applied = ref({ ...filters.value })
const root = '/ops/tasks/' + encodeURIComponent(props.id) + '/logs'
const { busy, perform } = useRecordAction()
const detail = ref<ScheduledTaskLog>()
const replay = ref<AuditLog[]>([])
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
    ElMessage.info(logLabel(result.lastMessage || result.lastStatus))
    detail.value = undefined
    emit('changed')
    await load()
  }, t('wave.retryConfirm',{node:readable(entry.nodeId)}))
}
const session = useSessionStore()
const audit = ref<InstanceType<typeof AuditTrace>>()
const { rows, page, size, total, loading, error, retryable, emptyText, load, changeSize, retry } =
  usePaginatedQuery<ScheduledTaskLog>(null, () => root, () => applied.value)
const statuses: Record<string,string> = { SUCCESS:'status.SUCCESS', FAILED:'status.FAILURE', SKIPPED_LOCKED:'monitor.skipped' }
const triggers: Record<string,string> = { SCHEDULED:'operations.triggerScheduled', MANUAL:'monitor.manual', MANUAL_RETRY:'wave.retry' }
const filterLabels = { source:'audit.source', triggerType:'wave.trigger', result:'wave.outcome' }
function triggerLabel(value?: string | null) {
  return value && Object.hasOwn(triggers, value) ? t(triggers[value]) : readable(value)
}
onMounted(() => load())
</script>

<template>
  <PageDialog :model-value="true" :title="[t('operations.history.title'),name && readable(name)].filter(Boolean).join(' · ')" append-to-body
    align-center width="min(920px,96vw)" @close="$emit('close')">
    <form class="toolbar" @submit.prevent="search">
      <ClearableInput v-model="filters.keyword" :placeholder="t('space.search')" :aria-label="t('space.search')" />
      <ClearableInput v-model="filters.nodeId" :placeholder="t('audit.instanceId')" :aria-label="t('audit.instanceId')" />
      <AdaptiveSelect v-for="(choices,key) in {source:sources, triggerType:triggers, result:statuses}" :key="key" v-model="filters[key]" clearable
        :placeholder="t(filterLabels[key])" :aria-label="t(filterLabels[key])">
        <el-option v-for="(label,value) in choices" :key="value" :label="t(label)" :value="value" />
      </AdaptiveSelect>
      <el-date-picker v-for="key in ['from','to']" :key="key" v-model="filters[key]" type="datetime" :aria-label="t('monitor.' + key)"
        :placeholder="t('monitor.' + key)" value-format="YYYY-MM-DDTHH:mm:ssZ" />
      <el-button :icon="Search" type="primary" native-type="submit">{{ t('common.search') }}</el-button>
      <el-button :icon="Refresh" :loading="loading" @click="load()">{{ t('common.refresh') }}</el-button>
    </form>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <TableEmpty v-if="!rows.length && !error" :text="emptyText" />
    <article v-for="log in rows" :key="log.id">
      <header>
        <TaskResult :status="log.status" />
        <b>{{ triggerLabel(log.triggerType) }}</b>
        <span>{{ sourceLabel(log.source) }}</span>
        <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="inspect(log.id!)" />
        <time>{{ dateTime(log.startedAt) }}</time>
        <span>{{ log.durationMs ?? '—' }} ms</span>
      </header>
      <p>{{ t('operations.executionInstance') }} · {{ readable(log.nodeId) }}</p>
      <p v-if="log.message" class="log-message"><TaskMessage :message="log.message" /></p>
      <div v-if="log.traceId">
        {{ t('audit.traceId') }} ·
        <code>{{ log.traceId }}</code>
        <TableActionIcon v-if="session.allowed('audit.view')" action="trace" :label="t('logs.correlate')"
          :disabled="audit?.busy" @click="audit?.trace(log.traceId)" />
      </div>
    </article>
    <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <PageDialog v-if="detail" :model-value="true" append-to-body :title="t('common.detail')" align-center width="min(680px,94vw)" @close="detail = undefined">
      <article>
        <b>{{ taskLabel(detail.taskCode, name) }} · <TaskResult :status="detail.status" /> · {{ triggerLabel(detail.triggerType) }} · {{ readable(detail.nodeId) }}</b>
        <p>{{ t('common.source') }} · {{ sourceLabel(detail.source) }}</p>
        <p>{{ t('space.tenant') }} · {{ readable(detail.tenantName) }}</p>
        <p>{{ dateTime(detail.startedAt) }} → {{ dateTime(detail.finishedAt) }} · {{ detail.durationMs }} ms</p>
        <p v-if="detail.traceId">{{ t('audit.traceId') }} · <code>{{ detail.traceId }}</code></p>
        <TaskMessage :message="detail.message" detailed />
        <p v-if="detail.retriedById">{{ t('error.TASK_ALREADY_RETRIED') }}</p>
        <TableActionIcon action="retry" :label="t('wave.retry')" v-if="session.allowed('ops.manage') && retryCandidate(detail)" :disabled="disabled || busy" @click="retryOnce(detail)" />
      </article>
      <h3>{{ t('wave.replay') }}</h3>
      <TableEmpty v-if="!replay.length" />
      <article v-for="item in replay" :key="item.id">
        <b>{{ dateTime(item.createdAt) }} · {{ logLabel(item.level) }} · {{ readable(item.instanceId) }}</b>
        <p>{{ triggerLabel(item.action) }} · {{ taskLabel(item.resource, item.resource === detail.taskCode ? name : undefined) }} · <TaskResult :status="item.detail" /></p>
      </article>
    </PageDialog>
    <AuditTrace ref="audit" />
  </PageDialog>
</template>

<style scoped>
.log-message { white-space:nowrap; overflow:hidden; text-overflow:ellipsis }
article { overflow-wrap:anywhere; padding:14px 0; border-bottom:1px solid var(--border) }
header { display:flex; align-items:center; flex-wrap:wrap; gap:8px }
time { margin-inline-start:auto }
article p { margin:5px 0; white-space:pre-wrap }
article div, time, article p:first-of-type { color:var(--muted); font-size:13px }
</style>
