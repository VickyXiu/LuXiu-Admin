<script setup lang="ts">
import { Close, Search } from '@element-plus/icons-vue'
import ExportDropdown from '../../components/ExportDropdown.vue'
import { computed, ref, shallowRef } from 'vue'
import { ElAlert, ElButton, ElTableColumn } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import ReportCriteria from './ReportCriteria.vue'
import { mergePagination } from '../../config/runtimeLimits'
import { criteria, filterValues, label, planOf } from './reportPlan'
import AdaptiveTable from '../../components/AdaptiveTable'
import ListPagination from '../../components/ListPagination.vue'
import MonitorStats from '../operations/components/MonitorStats.vue'
import { useSessionStore } from '../identity/stores/sessionStore'
import { binaryOptions, dictionaryLabel, localizedLabels, t } from '../localization/messages'
import { displayError, request, readPaginationConfiguration, saveBlob, type Row } from '../../utils/apiClient'
import type { ReportQuery, StaffReport, DatasetOption, ReportLimits, ReportOrg } from '../../types/v1.generated'
import { dateTime } from '../../utils/displayFormatters'
import { usePageGuard } from '../../hooks/workspaceState'
import { useRequestError } from '../../hooks/useRequestError'

const showRequestError = useRequestError()
const session = useSessionStore()
const accountStates = computed(() => binaryOptions(session.dicts.common_status, 'ENABLED', 'DISABLED'))
const employment = localizedLabels({
  ACTIVE: 'reports.active', PROBATION: 'reports.probation', RESIGNED: 'reports.resigned',
})
const states = localizedLabels({
  ENABLED: 'reports.enabled', DISABLED: 'reports.disabled', READY: 'status.READY', TRASHED: 'status.TRASHED',
})
function cellText(key: string, value: unknown) {
  if (value == null || (typeof value === 'string' && !value.trim())) return '—'
  const code = String(value)
  if (/^employee_?status$/i.test(key)) {
    const item = session.dicts.employee_status?.find(option => String(option.value) === code)
    if (item) return dictionaryLabel('employee_status', item)
    return employment[code] ?? value
  }
  if (/status|state/i.test(key) && states[code]) {
    return accountStates.value.find(item => item.value === code)?.label ?? states[code]
  }
  return value
}

const props = defineProps<{ report: Row; orgs: ReportOrg[]; dataset?:DatasetOption; limits?:ReportLimits }>()
defineEmits<{ close: [] }>()
const path = '/reports/' + props.report.id
const values = ref(filterValues(planOf(props.report.configJson)))
const filters = computed(()=>criteria(values.value))
const applied = shallowRef<typeof filters.value>()
const stale = computed(() => !!applied.value && JSON.stringify(filters.value) !== JSON.stringify(applied.value))
const result = shallowRef<Required<StaffReport>>()
const selectedSize = ref<number>()
// 报表的服务端默认容量可能超过普通列表上限，分页器需与返回的实际容量一致。
const pagination = computed(() => {
  const limits = readPaginationConfiguration()
  return mergePagination(limits,props.limits?.defaultPageSize,props.limits?.maxPageSize ?? Math.max(limits.maxSize,result.value?.pageSize ?? 0))
})
const error = ref('')
const pending = ref(false)
const exporting = ref(false)
usePageGuard(() => false, () => exporting.value)
const columns = computed(()=>result.value?.columns?.filter(col=>!!col.key) ?? [])
const summary = computed(() => Object.entries(result.value?.summary ?? {}).map(([key,value]) => ({
  label:label(key,[...columns.value,...(props.dataset?.fields ?? [])]), value:String(value ?? '—'),
})))
async function query(page = 1, pageSize = selectedSize.value) {
  if (pending.value || exporting.value) return
  selectedSize.value = pageSize
  const snapshot = filters.value
  const body: ReportQuery = { filters:snapshot, page, ...(pageSize != null && { pageSize }) }
  pending.value = true
  error.value = ''
  try {
    result.value = await request(path + '/query', { method: 'POST', body })
    applied.value = snapshot
  } catch (e) {
    error.value = displayError(e as Error)
    result.value = applied.value = undefined
  } finally { pending.value = false }
}
async function download(format: 'xlsx' | 'csv') {
  if (!result.value || !applied.value || stale.value || pending.value || exporting.value) return
  exporting.value = true
  try {
    const data = await request<Blob>(path + '/export', { method: 'POST', body: { filters: applied.value, format } satisfies ReportQuery, blob: true })
    saveBlob(data, props.report.code + '.' + format)
  } catch (e) { showRequestError(e) }
  finally { exporting.value = false }
}
void query()
</script>
<template>
  <PageDialog :model-value="true" :title="report.name" width="min(1100px,96vw)" :before-close="done => !exporting && done()" @close="$emit('close')">
    <p v-if="limits" class="scope">{{ t('wave.reportLimits',{...limits}) }}</p>
    <form class="toolbar" @submit.prevent="query()">
      <ReportCriteria v-model="values" :orgs="orgs" :dataset="dataset" :disabled="exporting" />
      <el-button :icon="Search" native-type="submit" type="primary" :loading="pending" :disabled="exporting">{{ t('common.search') }}</el-button>
      <ExportDropdown :loading="exporting" :disabled="pending || stale || !result" @select="download" />
    </form>
    <Transition name="form-feedback">
      <el-alert v-if="error || stale" :type="error ? 'error' : 'warning'" :closable="false" :title="error || t('insights.changed')" />
    </Transition>
    <template v-if="result">
      <p class="scope"><template v-if="result.scopeLabel !== t('insights.scope')">{{ t('insights.scope') }} · </template>{{ result.scopeLabel }}　{{ t('insights.time') }} · {{ dateTime(result.asOfTime) }}</p>
      <MonitorStats v-if="summary.length" :items="summary" />
      <AdaptiveTable style="margin-bottom:10px" :data="result.rows ?? []" :empty-text="t('common.noRecords')" data-card-below="780">
        <el-table-column v-for="column in columns" :key="column.key!" :prop="column.key!"
          :label="column.label || column.key!" :min-width="column.numeric ? 115 : 156" :align="column.numeric ? 'right' : 'left'">
          <template #default="{row}">{{ cellText(column.key!, row[column.key!]) }}</template>
        </el-table-column>
      </AdaptiveTable>
      <ListPagination :disabled="stale || pending || exporting" :pagination="pagination" :page="result.page" :size="result.pageSize" :total="result.total"
        @change="query($event)" @size="query(1,$event)" />
    </template>
    <template #footer><el-button :icon="Close" :disabled="exporting" @click="$emit('close')">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
<style scoped>
:deep(.el-table__body-wrapper .el-scrollbar__view) { padding-bottom:8px }
.scope { color:var(--muted); overflow-wrap:anywhere }
.monitor-stats { margin-bottom:12px }
</style>
