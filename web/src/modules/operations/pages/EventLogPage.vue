<script setup lang="ts">
import DirectoryFilter from '../components/DirectoryFilter.vue'
import { Checkbox as TCheckbox, Option as TOption, Tag as TTag } from 'tdesign-vue-next'
import LogTimeFilter from '../components/LogTimeFilter.vue'
import SysDict from '../../../components/SysDict.vue'
import ClientValue from '../components/ClientValue.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { computed, inject, onDeactivated, ref, shallowRef } from 'vue'
import { routeLocationKey } from 'vue-router'
import ArchiveControls from '../components/ArchiveControls.vue'
import RecordExport from '../../../components/RecordExport.vue'
import PagedRecords from '../../../components/PagedRecords.vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import ClearableInput from '../../../components/ClearableInput.vue'
import AuditTrace from '../components/AuditTrace.vue'
import { booleanOptions, t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'

import { request } from '../../../utils/apiClient'
import type { AuditLog } from '../../../types/v1.generated'
import { useRecordAction } from '../../../hooks/useRecordAction'
import LogDetail from '../components/LogDetail.vue'
import { actionLabel, clientLabels, clientWidths, logLabel, logLevelTheme, logPath, readable, resourceLabel, sourceLabel } from '../model/logPresentation'

const props = defineProps<{ runtime?: boolean }>()
const session = useSessionStore()
const records = ref<InstanceType<typeof PagedRecords>>()
const base = '/audit'
const canTrace = computed(() => session.allowed('audit.view'))
const allowIp = computed(() => session.allowed('audit.ip'))
const fullIp = ref(false)
const { perform, busy } = useRecordAction()
const log = shallowRef<AuditLog>()
let revision = 0
onDeactivated(() => { revision++; log.value = undefined; fullIp.value = false })
function inspect(id:string) {
  const current = ++revision
  void perform(async () => {
    const item = await request<AuditLog>(base + '/logs/' + encodeURIComponent(id))
    if (current === revision) log.value = item
  })
}
const path = props.runtime ? '/audit/runtime-logs' : base + '/logs'
const types: Record<string,string> = { LOGIN:'audit.login.title', OPERATION:'audit.operations.title', RUNTIME:'audit.runtime.title' }
const filters: Record<string,string> = { operatorAccount:'audit.actor', action:'audit.actionType', traceId:'audit.traceId', instanceId:'audit.instanceId',
      exceptionType:'wave.exception', requestPath:'monitor.path', statusCode:'monitor.statusCode' }
const labels: Record<string,string> = props.runtime ?
  { createdAt:'monitor.createdAt', level:'monitor.level', resource:'wave.resource', detail:'common.message', requestPath:'monitor.path', operatorAccount:'audit.actor', action:'audit.actionType', tenantName:'space.tenant' } :
  { createdAt:'monitor.createdAt', logType:'audit.logType', operatorAccount:'audit.actor', action:'audit.actionType', tenantName:'space.tenant', requestPath:'monitor.path' }

Object.assign(labels, { httpMethod:'monitor.method', statusCode:'monitor.statusCode', durationMs:'monitor.duration', ip:'audit.ip', ...clientLabels, traceId:'audit.traceId',
  source:'audit.source', instanceId:'audit.instanceId', exceptionType:'wave.exception' })
// 审计表在 1634px 可视宽度下完整展示至 IP 归属地，联查按钮占用的 12px 从该列预留。
const widths = computed(() => ({
  ...clientWidths, resource:218, detail:200, traceId:240, instanceId:182,
  ...(props.runtime ? { requestPath:192, tenantName:180, action:146 } : {
    operatorAccount:112, action:144, tenantName:168, requestPath:168, ip:100,
    browser:116, operatingSystem:128, ipRegion:canTrace.value ? 128 : 140,
  }),
}))
const query = inject(routeLocationKey, null)?.query
const initialFilters: Record<string,string> = {}
if (!props.runtime && typeof query?.logType === 'string' && Object.hasOwn(types, query.logType)) initialFilters.logType = query.logType
const trace = query?.traceId ?? query?.requestId
if (typeof trace === 'string') initialFilters.traceId = trace
const audit = ref<InstanceType<typeof AuditTrace>>()
</script>
<template>
  <PagedRecords ref="records" :initial-filters="initialFilters" :path="path" :actions-width="canTrace ? 90 : 78" :title="runtime ? 'audit.runtime.title' : 'monitor.audit'" :labels="labels"
    :widths="widths" :wrap-columns="runtime ? undefined : ['ipRegion']">
    <template v-if="!runtime" #header="{ filters: applied, loading }">
      <ArchiveControls @archived="records?.load()" />
      <t-checkbox v-if="allowIp" v-model="fullIp">{{ t('audit.exportIp') }}</t-checkbox>
      <RecordExport :path="path + '/export'" name="audit-logs" :filters="allowIp && fullIp ? { ...applied, fullIp:true } : applied"
        :confirmation="allowIp && fullIp ? t('wave.ipWarning') : undefined" :disabled="loading" />
    </template>
    <template #filters="{ filters: form }">
      <DirectoryFilter kind="tenant" v-model="form.tenantId" />
      <SysDict mode="select" code="log_type" v-if="!runtime" v-model="form.logType" clearable :placeholder="t('audit.logType')" :aria-label="t('audit.logType')" />
      <SysDict mode="select" code="log_level" v-if="runtime" v-model="form.level" clearable :placeholder="t('monitor.level')" :aria-label="t('monitor.level')" />
      <ClearableInput v-for="(label,key) in filters" :key="key" v-model="form[key]" :placeholder="t(label)" :aria-label="t(label)" />
      <SysDict mode="select" code="log_source" v-model="form.source" clearable :placeholder="t('audit.source')" :aria-label="t('audit.source')" />
      <SysDict mode="select" code="access_realm" v-model="form.realm" clearable :placeholder="t('wave.realm')" :aria-label="t('wave.realm')" />
      <AdaptiveSelect v-model="form.success" clearable :placeholder="t('wave.outcome')" :aria-label="t('wave.outcome')">
        <t-option v-for="item in booleanOptions(session.dicts.log_result)" :key="String(item.value)" v-bind="item" />
      </AdaptiveSelect>
      <LogTimeFilter v-for="key in ['from','to']" :key="key" v-model="form[key]" :label="'monitor.' + key" />
    </template>
    <template #source="{ row }">{{ sourceLabel(row.source) }}</template>
    <template #tenantName="{ row }">{{ readable(row.tenantName) }}</template>
    <template #instanceId="{ row }">{{ readable(row.instanceId) }}</template>
    <template #operatorAccount="{ row }">{{ readable(row.operatorAccount) }}</template>
    <template #requestPath="{ row }">{{ logPath(row.requestPath) || '—' }}</template>
    <template v-for="(_, field) in clientLabels" :key="field" #[field]="{ row }"><ClientValue :client="row" :field="field" /></template>
    <template #actions="{ row }">
      <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="inspect(row.id)" />
      <TableActionIcon v-if="row.traceId && canTrace" action="trace" :label="t('logs.correlate')"
        :disabled="audit?.busy" @click="audit?.trace(row.traceId)" />
    </template>
    <template #resource="{ row }"><span class="log-resource">{{ resourceLabel(row.resource) }}</span></template>
    <template #action="{ row }"><span class="log-action">{{ actionLabel(row.action, row.resource) }}</span></template>
    <template #detail="{ row }">{{ logLabel(row.detail) }}</template>
    <template #level="{ row }">
      <t-tag variant="light-outline" v-if="row.level" :theme="logLevelTheme(row.level)" data-tone="info">{{ logLabel(row.level) }}</t-tag><template v-else>—</template>
    </template>
    <template #logType="{ row }">{{ t(types[row.logType] || 'audit.operations.title') }}</template>
  </PagedRecords>
  <LogDetail v-if="log" :log="log" :base="base" :allow-ip="allowIp" @close="log = undefined" />
  <AuditTrace ref="audit" />
</template>
