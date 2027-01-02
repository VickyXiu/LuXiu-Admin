<script setup lang="ts">
import BooleanTag from '../../../components/BooleanTag.vue'
import { Button as TButton, Option as TOption, Tabs as TTabs, TabPanel as TTabPanel } from 'tdesign-vue-next'
import SysDict from '../../../components/SysDict.vue'
import { FileCopyIcon as Files, LinkIcon as Link, ViewListIcon as List } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { computed, inject, onDeactivated, ref, shallowRef } from 'vue'
import { routeLocationKey } from 'vue-router'
import PagedRecords from '../../../components/PagedRecords.vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import ClearableInput from '../../../components/ClearableInput.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { OpenApiCallLog } from '../../../types/v1.generated'
import { request } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { binaryOptions, t } from '../../configuration/composables/messageStore'
import AuditTrace from '../../operations/components/AuditTrace.vue'
import { logPath, readable, sourceLabel } from '../../operations/model/logPresentation'
import CallTimeline from '../components/CallTimeline.vue'

const session = useSessionStore()
const canTrace = computed(() => session.allowed('audit.view'))
const audit = ref<InstanceType<typeof AuditTrace>>()
const batches = ref(false)
const detail = shallowRef<OpenApiCallLog>()
const { busy, perform } = useRecordAction()
const filters = { appKey:'integrations.key', statusCode:'monitor.statusCode', scope:'openapi.endpointCode', traceId:'audit.traceId' }
const labels = { calledAt:'monitor.calledAt', appKey:'integrations.key', endpoint:'monitor.endpoint', scope:'openapi.endpointCode',
  httpMethod:'monitor.method', statusCode:'monitor.statusCode', durationMs:'monitor.duration', ip:'audit.ip', traceId:'audit.traceId',
  reused:'wave.reused', attempt:'wave.attempt', batchCount:'wave.batchSize', source:'audit.source' }
const fields = { ...labels, requestId:'wave.requestId', verifyMs:'wave.verifyMs', errorCode:'openapi.errorCode' }
const query = inject(routeLocationKey,null)?.query
const initial = { traceId:typeof query?.traceId === 'string' ? query.traceId : undefined }
const reuseOptions = computed(() => binaryOptions(session.dicts.yes_no, true, false))
function yesNo(value?:boolean|null) {
  if (value == null) return '—'
  return reuseOptions.value.find(item => item.value === value)?.label ?? t(value ? 'common.yes' : 'common.no')
}
const section = ref('detail')
let revision = 0
function clear() { revision++; detail.value = undefined }
onDeactivated(clear)
function inspect(id:string) {
  if (busy.value) return
  const current = ++revision
  void perform(async () => {
    const row = await request<OpenApiCallLog>('/open-api/calls/' + encodeURIComponent(id))
    if (current !== revision) return
    section.value = 'detail'
    detail.value = row
  })
}
</script>
<template>
  <PagedRecords :key="String(batches)" :path="batches ? '/open-api/batches' : '/open-api/calls'" :labels="labels"
    :initial-filters="initial" :title="batches ? 'wave.batches' : 'openapi.callRecords.title'"
    :widths="{ endpoint:188, traceId:418, scope:150, appKey:165 }" :actions-width="canTrace ? 90 : 78">
    <template #header>
      <t-button theme="default" variant="outline" :disabled="busy" @click="batches = !batches"><template #icon><component :is="batches ? List : Files" /></template>{{ t(batches ? 'wave.calls' : 'wave.batches') }}</t-button>
    </template>
    <template #filters="{ filters: form }">
      <ClearableInput v-for="(label,key) in filters" :key="key" v-model="form[key]" :placeholder="t(label)" :aria-label="t(label)" />
      <SysDict mode="select" code="log_source" v-model="form.source" clearable :placeholder="t('audit.source')" :aria-label="t('audit.source')" />
      <AdaptiveSelect v-if="!batches" v-model="form.reused" clearable :placeholder="t('wave.reused')" :aria-label="t('wave.reused')">
        <t-option v-for="item in reuseOptions" :key="String(item.value)" v-bind="item" />
      </AdaptiveSelect>
    </template>
    <template #endpoint="{row}">{{ logPath(row.endpoint) || '—' }}</template>
    <template #source="{row}">{{ sourceLabel(row.source) }}</template>
    <template #reused="{row}"><BooleanTag :value="row.reused">{{ yesNo(row.reused) }}</BooleanTag></template>
    <template #actions="{ row }">
      <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="inspect(row.id)" />
      <TableActionIcon v-if="row.traceId && canTrace" action="trace" :label="t('logs.correlate')"
        :disabled="audit?.busy" @click="audit?.trace(row.traceId)" />
    </template>
  </PagedRecords>
  <PageDialog v-if="detail" :model-value="true" align-center width="min(1080px,96vw)" :title="t('openapi.callDetail')" @close="clear">
    <t-tabs class="tabs-nav-only" v-if="detail.requestId || detail.batchCount" v-model="section">
      <t-tab-panel value="detail" :label="t('common.detail')" />
      <t-tab-panel v-if="detail.requestId" value="attempts" :label="t('wave.attemptHistory')" />
      <t-tab-panel v-if="detail.batchCount" value="items" :label="t('openapi.batch')" />
    </t-tabs>
    <template v-if="section === 'detail'">
    <dl>
      <div v-for="(label,key) in fields" :key="key">
        <dt>{{ t(label) }}</dt>
        <dd v-if="key === 'traceId' && detail.traceId && canTrace">
          <t-button theme="primary" variant="text" :disabled="audit?.busy" @click="audit?.trace(detail.traceId)"><template #icon><Link /></template>{{ detail.traceId }}</t-button>
        </dd>
        <dd v-else-if="key === 'calledAt'">{{ dateTime(detail.calledAt) }}</dd>
        <dd v-else-if="key === 'reused'">{{ yesNo(detail.reused) }}</dd>
        <dd v-else-if="key === 'source'">{{ sourceLabel(detail.source) }}</dd>
        <dd v-else-if="key === 'endpoint'">{{ logPath(detail.endpoint) || '—' }}</dd>
        <dd v-else-if="key === 'errorCode'">{{ t('error.'+detail.errorCode, {}, '—') }}</dd>
        <dd v-else>{{ readable(detail[key]) }}</dd>
      </div>
    </dl>
    <b>{{ t('wave.requestSummary') }}</b><pre>{{ detail.requestSummary ? readable(detail.requestSummary) : t('openapi.notCollected') }}</pre>
    <b>{{ t('wave.responseSummary') }}</b><pre>{{ detail.responseSummary ? readable(detail.responseSummary) : t('openapi.notCollected') }}</pre>
    <p v-if="detail.reused">{{ t('openapi.reuse') }}</p>
    </template>
    <CallTimeline v-else-if="detail.id" :key="section + detail.id" :id="detail.id" :items="section === 'items'"
      :busy="busy" :can-trace="canTrace" @inspect="inspect" @trace="audit?.trace($event)" />
  </PageDialog>
  <AuditTrace ref="audit" />
</template>
<style scoped>
dl { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(100%,208px),1fr)); gap:12px; overflow-wrap:anywhere }
dt { color:var(--muted); font-size:var(--td-font-size-body-small) }
dd { margin:4px 0 0 }
pre { margin:8px 0 12px; border-radius:8px; padding:12px; background:var(--hover); white-space:pre-wrap; overflow-wrap:anywhere }
dd .t-button {
  height:auto; min-height:var(--td-comp-size-m); max-width:100%; text-align:start; padding-block:4px;
  white-space:normal; overflow-wrap:anywhere;
}
dd .t-button :deep(.t-button__text) { white-space:normal; overflow-wrap:anywhere }
</style>
