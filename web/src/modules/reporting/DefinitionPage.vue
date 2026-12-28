<script setup lang="ts">
import RowStatusSwitch from '../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { computed, inject, ref, shallowRef } from 'vue'
import { routeLocationKey } from 'vue-router'
import { ElAlert, ElButton, ElMessage, ElTag } from 'element-plus'
import { Plus } from '@element-plus/icons-vue'
import SysDict from '../../components/SysDict.vue'
import PagedRecords from '../../components/PagedRecords.vue'
import DynamicFormDialog, { type FormField } from '../../components/DynamicFormDialog.vue'
import { request, type Row } from '../../utils/apiClient'
import { readStatusDetail, useRecordAction } from '../../hooks/useRecordAction'
import { initialStatus, useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import type { DatasetTenant, ReportOptions, GrantInput, ReportInput, DatasetInput, PrintInput } from '../../types/v1.generated'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import ReportResults from './ReportResults.vue'
import TemplateDesigner from './TemplateDesigner.vue'
import BusinessPrint from './BusinessPrint.vue'
import ReportDesigner from './ReportDesigner.vue'
import { planOf, sources, validPlan } from './reportPlan'
import ListQueryError from '../../components/ListQueryError.vue'
import type { DatasetOption, ReportLimits, ReportOrg, PrintLimits, PrintSource, PrintTemplateVersion } from '../../types/v1.generated'
import PrintSnapshot from './PrintSnapshot.vue'

const props = defineProps<{ resource: 'report-datasets' | 'reports' | 'print-templates' }>()
const datasets = props.resource === 'report-datasets'
const print = props.resource === 'print-templates'
const path = '/' + props.resource
const title = datasets ? 'reports.datasets.title' : print ? 'printing.templates.title' : 'insights.reports'
const session = useSessionStore()
const manage = computed(() => session.allowed(datasets ? 'datasets.manage' : print ? 'print.manage' : 'report.manage'))
const labels: Record<string,string> = { name:'common.name', code:'common.code' }
if (datasets) Object.assign(labels, { sourceType:'insights.source', description:'common.description', grantedTenantIds:'reports.tenantGrant' })
else if (print) Object.assign(labels, { lifecycle:'wave.lifecycle', category:'common.category', paperSize:'insights.paper', orientation:'insights.orientation', publishedVersion:'printing.version' })
else labels.datasetId = 'reports.dataset'
Object.assign(labels, { status:'common.status', updatedAt:'audit.updatedAt' })
const list = ref<InstanceType<typeof PagedRecords>>()
const { busy, perform, toggleStatus } = useRecordAction()
const edit = shallowRef<{ row?: Row; grants?: boolean }>()
const form = ref<Row>({})
const failure = shallowRef<Error>()
const reports = !datasets && !print
const printLimits = useSnapshot<PrintLimits>('/print-templates/limits')
const reportLimits = useSnapshot<ReportLimits>('/reports/limits')
const bindings = shallowRef<PrintSource[]>([])
const business = shallowRef<{row:Row; version?:PrintTemplateVersion}>()
const retired = (row:Row) => print && row.lifecycle==='RETIRED'
const isPublic = (row:Row) => row.grantConfigured === false
const options = useSnapshot<ReportOptions>('/reports/options')
if (print) onPageVisit(()=>printLimits.load())
if (reports) {
  let reportId = inject(routeLocationKey, null)?.query.reportId
  onPageVisit(async () => {
    const id = reportId
    reportId = undefined
    const [available] = await Promise.all([options.load(),reportLimits.load()])
    if (available && typeof id === 'string' && /^\d+$/.test(id)) {
      void perform(async () => {
        const report = await request<Row>('/reports/' + id)
        showReport(report)
      })
    }
  })
}
const tenants = shallowRef<DatasetTenant[]>([])
const choices = computed(() => datasets ? tenants.value : options.data.value?.datasets ?? [])
const dataset = computed(()=>options.data.value?.datasets?.find(d=>d.id===form.value.datasetId))
const results = shallowRef<{ report: Row; orgs: ReportOrg[]; dataset:DatasetOption; limits?:ReportLimits }>()
const snapshot = shallowRef<{ row: Row; history: boolean }>()
const selectOptions = computed(() => choices.value.map(item => ({ value:item.id, label:item.name + ' · ' + item.code })))
const fields = computed<FormField[]>(() => {
  if (edit.value?.grants) return [{ key:'tenantIds', label:t('reports.tenantGrant'), help:(isPublic(edit.value.row!) ? t('insights.publicHint')+' ' : '')+t('wave.grantHint'), kind:'select', multiple:true, options:selectOptions.value }]
  const items: FormField[] = [
    { key:'name', label:t('common.name'), required:true, max:100 },
    { key:'code', label:t('common.code'), required:true, disabled:!!edit.value?.row?.builtIn, max:64 },
    { key:'status', label:t('common.status'), kind:'select', required:true, options:session.dicts.common_status?.map(o => ({ label:o.label, value:Number(o.value) })) },
  ]
  if (datasets) items.push(
    { key:'sourceType', label:t('insights.source'), required:true, kind:edit.value?.row?.builtIn?'text':'select',
      options:sources.map(value=>({value,label:t('wave.'+value)+' · '+value})), disabled:!!edit.value?.row?.builtIn },
    { key:'description', label:t('common.description'), max:500 },
  )
  else items.push({ key:'datasetId', label:t('reports.dataset'), kind:'select', required:true,
    options:selectOptions.value, help:choices.value.length ? undefined : t('wave.noAccess') })
  const key = datasets ? 'columnsJson' : 'configJson'
  items.push({ key, label:t('insights.' + key), kind:'textarea', required:true, validate: input => {
    if (reports) {
      const plan = planOf(String(input))
      if (!dataset.value) return t('wave.noAccess')
      return plan && validPlan(plan,dataset.value,reportLimits.data.value) ? '' : t('error.REPORT_DEFINITION_INVALID')
    }
    try {
      JSON.parse(String(input))
      return ''
    } catch { return t('insights.json') }
  } })
  return items
})
function open(row?: Row, grants = false) {
  if (!manage.value || (row && retired(row))) return
  void perform(async () => {
    const detail = row ? await request(path + '/' + row.id) : undefined
    if (detail && retired(detail)) throw new Error(t('error.PRINT_RETIRED'))
    if (print) bindings.value = await request<PrintSource[]>(path+'/bindings')
    if (grants) tenants.value = await request<DatasetTenant[]>(path + '/tenant-options')
    else if (!print && !datasets && !await options.load()) return
    failure.value = undefined
    edit.value = { row:detail, grants }
    if (print) return
    const defaults: Row = { status:initialStatus(session.dicts.common_status), columnsJson:'[]', configJson:'{}' }
    form.value = grants ? { tenantIds:[...detail!.grantedTenantIds] } :
      Object.fromEntries(fields.value.map(({ key }) => [key, detail ? detail[key] : defaults[key]]))
  })
}
function save() {
  if (!edit.value || !manage.value) return
  const { row, grants } = edit.value
  void perform(async () => {
    failure.value = undefined
    try {
      const url = path + (row ? '/' + row.id : '') + (grants ? '/grants' : '')
      const input = { ...form.value, status:form.value.status, version:row?.version }
      const body = grants ? { tenantIds:form.value.tenantIds } satisfies GrantInput
        : datasets ? { ...input, sourceType:form.value.sourceType, columnsJson:form.value.columnsJson } satisfies DatasetInput
        : { ...input, configJson:form.value.configJson } satisfies ReportInput
      await request(url, { method:row ? 'PUT' : 'POST', body })
      edit.value = undefined
      await list.value?.load(row ? undefined : 1)
    } catch (e) { failure.value = e as Error }
  })
}
async function toggle(row: Row, enabled: boolean) {
  if (!manage.value || !row.id || retired(row)) return
  const url = path + '/' + row.id
  await toggleStatus(row.name, enabled, async () => {
    const detail = await readStatusDetail(url, row)
    if (retired(detail)) throw new Error(t('error.PRINT_RETIRED'))
    const common = { code:detail.code, name:detail.name, status:enabled ? 1 : 2, version:row.version }
    // 不提交授权范围或打印绑定，保留现有配置及已发布快照。
    const body: DatasetInput | ReportInput | PrintInput = datasets
      ? { ...common, sourceType:detail.sourceType, description:detail.description, columnsJson:detail.columnsJson }
      : print ? { ...common, category:detail.category, paperSize:detail.paperSize, orientation:detail.orientation, layoutJson:detail.layoutJson }
      : { ...common, datasetId:detail.datasetId, configJson:detail.configJson }
    await request(url, { method:'PUT', body })
  }, async () => list.value?.load())
}
function showReport(report:Row) {
  const available = options.data.value?.datasets?.find(d=>d.id===report.datasetId)
  if (!available) return ElMessage.warning(t('wave.noAccess'))
  results.value = { report, dataset:available, limits:reportLimits.data.value, orgs:options.data.value?.orgs ?? [] }
}
function run(report: Row) {
  void perform(async () => { if (await options.load()) showReport(report) })
}
function retire(row:Row) {
  if (!print || retired(row) || !manage.value) return
  void perform(async()=>{
    await request(path+'/'+row.id+'/retire',{method:'POST'})
    ElMessage.success(t('common.done'))
    await list.value?.load()
  },t('wave.retireConfirm',{name:row.name}))
}
function change(row: Row, publish = false) {
  if (!manage.value || retired(row) || (!publish && row.builtIn)) return
  void perform(async () => {
    const url = path + '/' + row.id
    if (publish) {
      const updated = await request(url + '/publish', { method:'POST' })
      ElMessage.success(t('printing.publishedVersion', { version:updated.publishedVersion }))
    } else await request(url, { method:'DELETE' })
    await list.value?.load()
  }, t(publish ? 'printing.publishQuestion' : 'common.confirmDelete', { name:row.name }))
}
</script>
<template>
  <template v-if="reports">
    <ListQueryError :error="options.error.value" retryable @retry="options.load()" />
    <ListQueryError :error="reportLimits.error.value" retryable @retry="reportLimits.load()" />
    <Transition name="form-feedback">
      <el-alert v-if="options.data.value && !options.data.value.datasets?.length" type="warning" :closable="false" :title="t('wave.noAccess')" />
    </Transition>
    <small v-if="reportLimits.data.value">{{ t('wave.reportLimits',{...reportLimits.data.value}) }}</small>
  </template>
  <template v-if="print">
    <ListQueryError :error="printLimits.error.value" retryable @retry="printLimits.load()" />
    <small v-if="printLimits.data.value">{{ t('wave.printLimits',{...printLimits.data.value}) }}</small>
  </template>
  <PagedRecords ref="list" :path="path" :title="title" :labels="labels" :actions-width="print || manage ? 120 : 78">
    <template #header><el-button v-if="manage" type="primary" :icon="Plus" :disabled="busy" @click="open()">{{ t('common.add') }}</el-button></template>
    <template #status="{row,loading}">
      <RowStatusSwitch :value="row.status" :name="row.name" :writable="manage"
        :disabled="busy || loading || !row.id || retired(row)" :toggle="next => toggle(row,next)" />
    </template>
    <template #sourceType="{row}">{{ row.sourceType ? t('wave.'+row.sourceType,{},row.sourceType) : '—' }}</template>
    <template #grantedTenantIds="{ row }">{{ isPublic(row) ? t('insights.public') : row.grantedTenantIds?.length || t('reports.notGranted') }}</template>
    <template #datasetId="{ row }">{{ options.data.value?.datasets?.find(d => d.id === row.datasetId)?.name || row.datasetId }}</template>
    <template #lifecycle="{row}">
      <el-tag :type="retired(row) ? 'info' : row.lifecycle==='PUBLISHED' ? 'success' : 'warning'">{{ t(retired(row)?'wave.RETIRED':'status.'+row.lifecycle) }}</el-tag>
    </template>
    <template #orientation="{ row }">{{ t('insights.' + row.orientation, {}, row.orientation) }}</template>
    <template #publishedVersion="{ row }">{{ row.publishedVersion || t('printing.unpublished') }}</template>
    <template #filters="{ filters }">
      <SysDict v-model="filters.status" mode="select" code="common_status" numeric clearable :placeholder="t('common.status')" :aria-label="t('common.status')" />
    </template>
    <template #actions="{ row }">
      <TableActionIcon action="grant" :label="t('reports.tenantGrant')" v-if="datasets" :disabled="busy" @click="open(row,true)" />
      <template v-else-if="print">
        <TableActionIcon action="preview" :label="t('common.preview')" :disabled="busy" @click="snapshot = { row, history:false }" />
        <TableActionIcon action="history" :label="t('insights.history')" :disabled="busy" @click="snapshot = { row, history:true }" />
        <TableActionIcon action="print" :label="t('wave.businessPrint')" v-if="!retired(row)" :disabled="busy || row.status!==1 || !row.publishedVersion" @click="business={row}" />
        <TableActionIcon action="retire" :label="t('wave.retire')" v-if="manage && !retired(row)" :disabled="busy" @click="retire(row)" />
        <TableActionIcon action="publish" :label="t('common.publish')" v-if="manage && !retired(row)" :disabled="busy" @click="change(row,true)" />
      </template>
      <TableActionIcon action="search" :label="t('common.search')" v-else :disabled="busy || row.status !== 1" @click="run(row)" />
      <template v-if="manage && !retired(row)">
        <TableActionIcon action="edit" :label="t('common.edit')" :disabled="busy" @click="open(row)" />
        <TableActionIcon action="delete" :label="t('common.delete')" :disabled="busy || row.builtIn" @click="change(row)" />
      </template>
    </template>
  </PagedRecords>
  <TemplateDesigner v-if="edit && print" :row="edit.row" :sources="bindings" :limits="printLimits.data.value"
    @close="edit=undefined" @saved="list?.load()" />
  <DynamicFormDialog v-else-if="edit" v-model="form" open :title="edit.grants ? t('reports.tenantGrant') + ' · ' + edit.row?.name :
    t(edit.row ? 'common.edit' : 'common.add') + ' · ' + t(title)" :fields="fields" :pending="busy" :error="failure"
    :confirm-label="t('common.save')" @close="edit = undefined" @submit="save"
    :columns="datasets ? 1 : 2" :width="!datasets ? 'min(1060px,96vw)' : undefined">
    <template #after-fields>
      <ReportDesigner v-if="reports && dataset" v-model="form.configJson" :dataset="dataset" :limits="reportLimits.data.value"
        :orgs="options.data.value?.orgs ?? []" :pending="busy" />
    </template>
  </DynamicFormDialog>
  <ReportResults v-if="results" v-bind="results" @close="results = undefined" />
  <PrintSnapshot v-if="snapshot" v-bind="snapshot" @close="snapshot = undefined"
    @business="business={row:snapshot.row,version:$event}; snapshot=undefined" />
  <BusinessPrint v-if="business" v-bind="business" @close="business=undefined" />
</template>
