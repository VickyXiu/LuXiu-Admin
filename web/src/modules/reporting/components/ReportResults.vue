<script setup lang="ts">
import { relationName } from '../../../utils/displayFormatters'
import { Alert as TAlert, Button as TButton } from 'tdesign-vue-next'
import { CloseIcon as Close, SearchIcon as Search } from 'tdesign-icons-vue-next'
import ExportDropdown from '../../../components/ExportDropdown.vue'
import { computed, ref, shallowRef } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import ReportCriteria from './ReportCriteria.vue'
import { mergePagination } from '../../../config/runtimeLimits'
import { criteria, filterValues, label, planOf, readableKey } from '../model/reportPlan'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListPagination from '../../../components/ListPagination.vue'
import MonitorStats from '../../operations/components/MonitorStats.vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { binaryOptions, localizedLabels, t } from '../../configuration/composables/messageStore'
import { displayError, request, readPaginationConfiguration, saveBlob, type Row } from '../../../utils/apiClient'
import type { DatasetOption, ReportQuery, StaffReport, ReportLimits, ReportOrg } from '../../../types/v1.generated'
import { dateTime } from '../../../utils/displayFormatters'
import { usePageGuard } from '../../../hooks/workspaceState'
import { useRequestError } from '../../../hooks/useRequestError'

const showRequestError = useRequestError()
const session = useSessionStore()
const accountStates = computed(() => binaryOptions(session.dicts.common_status, 'ENABLED', 'DISABLED'))
const employment = localizedLabels({
  ACTIVE: 'reports.active', PROBATION: 'reports.probation', RESIGNED: 'reports.resigned',
})
const states = localizedLabels({
  ENABLED: 'reports.enabled', DISABLED: 'reports.disabled', READY: 'status.READY', TRASHED: 'status.TRASHED',
})
const enumDictionaries = computed<Record<string,string>>(() => ({
  status:props.dataset?.sourceType === 'notices' ? 'notice_status' : 'common_status',
  state:'file_state', employeeStatus:'employee_status', noticeType:'notice_type', priority:'notice_priority',
}))
function cellText(key: string, value: unknown) {
  if (value == null || (typeof value === 'string' && !value.trim())) return '—'
  const code = String(value)
  if (key === 'orgId') return relationName(code, props.orgs.find(org => org.id === code)?.name) || '—'
  if (key === 'id' || /Id$/.test(key) || /^\d{15,19}$/.test(code)) return '—'
  const options = props.dataset?.filters?.find(field => field.key === key)?.options
  if (options != null) return relationName(code, options.find(item => item.value === code)?.label) || '—'
  const dictionary = enumDictionaries.value[key]
  if (!dictionary) return value
  const item = session.dicts[dictionary]?.find(option => String(option.value) === code)
  if (item) return item.label?.trim() || '—'
  if (dictionary === 'employee_status') return employment[code] ?? '—'
  if (dictionary === 'common_status') return accountStates.value.find(option => option.value === code)?.label ?? states[code] ?? '—'
  if (dictionary === 'file_state') return states[code] ?? '—'
  return '—'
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
const columns = computed(()=>result.value?.columns?.filter(col=>readableKey(col.key)) ?? [])
const summary = computed(() => Object.entries(result.value?.summary ?? {}).filter(([key])=>readableKey(key)).map(([key,value]) => ({
  label:label(key,[...columns.value,...(props.dataset?.fields ?? [])]), value:String(cellText(key,value)),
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
      <t-button theme="primary" type="submit" :loading="pending" :disabled="exporting"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
      <ExportDropdown :loading="exporting" :disabled="pending || stale || !result" @select="download" />
    </form>
    <Transition name="form-feedback">
      <t-alert v-if="error || stale" :theme="error ? 'error' : 'warning'" :message="error || t('insights.changed')" />
    </Transition>
    <template v-if="result">
      <p class="scope"><template v-if="result.scopeLabel !== t('insights.scope')">{{ t('insights.scope') }} · </template>{{ result.scopeLabel }} · {{ t('insights.time') }} · {{ dateTime(result.asOfTime) }}</p>
      <MonitorStats v-if="summary.length" :items="summary" />
      <AdaptiveTable :data="result.rows ?? []" :empty-text="t('common.noRecords')" data-card-below="780">
        <RecordColumn v-for="column in columns" :key="column.key!" :col-key="column.key!"
          :title="label(column.key!,[column,...(dataset?.fields ?? [])])" :min-width="column.numeric ? 115 : 156" :align="column.numeric ? 'right' : 'left'">
          <template #default="{row}">{{ cellText(column.key!, row[column.key!]) }}</template>
        </RecordColumn>
      </AdaptiveTable>
      <ListPagination :disabled="stale || pending || exporting" :pagination="pagination" :page="result.page" :size="result.pageSize" :total="result.total"
        @change="query($event)" @size="query(1,$event)" />
    </template>
    <template #footer><t-button theme="default" variant="outline" :disabled="exporting" @click="$emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
<style scoped>
.scope { color:var(--muted); overflow-wrap:anywhere }
</style>
