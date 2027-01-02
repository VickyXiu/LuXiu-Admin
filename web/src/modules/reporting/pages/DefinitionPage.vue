<script setup lang="ts">
import { settingSource, useOverrides } from '../../configuration/composables/useOverrides'
import { Alert as TAlert, Button as TButton, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { computed, inject, ref, shallowRef, watch } from 'vue'
import { routeLocationKey } from 'vue-router'
import { AddIcon as Plus } from 'tdesign-icons-vue-next'
import SysDict from '../../../components/SysDict.vue'
import PagedRecords from '../../../components/PagedRecords.vue'
import DynamicFormDialog, { type FormField } from '../../../components/DynamicFormDialog.vue'
import { request, type Row } from '../../../utils/apiClient'
import { relationName } from '../../../utils/displayFormatters'
import { readStatusDetail, useRecordAction } from '../../../hooks/useRecordAction'
import { initialStatus, useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import type { DatasetTenant, ReportSourceOption, ReportOptions, ReportQuery, GrantInput, ReportInput, DatasetInput, PrintInput } from '../../../types/v1.generated'
import { onPageVisit, useSnapshot } from '../../collaboration/composables/useActivity'
import ReportResults from '../components/ReportResults.vue'
import TemplateDesigner from '../components/TemplateDesigner.vue'
import BusinessPrint from '../components/BusinessPrint.vue'
import ReportDesigner from '../components/ReportDesigner.vue'
import { keys, label, planForDataset, planOf, reportChoices, validPlan } from '../model/reportPlan'
import ListQueryError from '../../../components/ListQueryError.vue'
import type { DatasetOption, ReportLimits, ReportOrg, PrintLimits, PrintSource, PrintTemplateVersion } from '../../../types/v1.generated'
import PrintSnapshot from '../components/PrintSnapshot.vue'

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
const { canReset, restore } = useOverrides(busy)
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
const sources = useSnapshot<ReportSourceOption[]>('/report-datasets/source-options')
if (datasets) onPageVisit(()=>sources.load())
const sourceOptions = computed(() => {
  const choices = reportChoices(sources.data.value)
  const selected = edit.value?.row?.sourceType
  return selected && !choices.some(item => item.value === selected)
    ? [...choices,{ value:selected, label:'—', disabled:true }] : choices
})
const sourceName = (value:string) => sourceOptions.value.find(item=>item.value === value)?.label?.trim() || '—'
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
const source = computed(() => sources.data.value?.find(item => item.value === form.value.sourceType))
const columnOptions = computed(() => keys(source.value).map(value => ({ value, label:label(value,source.value?.fields) })))
function selectedColumns(value:unknown) {
  const columns = Array.isArray(value) ? value.filter(key => columnOptions.value.some(item => item.value === key)) : []
  return columns.length ? columns : undefined
}
watch(() => form.value.datasetId, () => {
  if (reports) form.value.plan = planForDataset(form.value.plan, dataset.value)
}, {flush:'sync'})
watch(() => form.value.sourceType, () => {
  if (datasets) form.value.columns = selectedColumns(form.value.columns)
}, {flush:'sync'})
const results = shallowRef<{ report: Row; orgs: ReportOrg[]; dataset:DatasetOption; limits?:ReportLimits }>()
const snapshot = shallowRef<{ row: Row; history: boolean }>()
const selectOptions = computed(() => choices.value.map(item => ({ value:item.id, label:relationName(item.id, item.name) || '—' })))
const datasetName = (id:string) => relationName(id, options.data.value?.datasets?.find(dataset => dataset.id === id)?.name) || '—'
const fields = computed<FormField[]>(() => {
  if (edit.value?.grants) return [{ key:'tenantIds', label:t('reports.tenantGrant'), help:(isPublic(edit.value.row!) ? t('insights.publicHint')+' ' : '')+t('wave.grantHint'), kind:'select', multiple:true, options:selectOptions.value }]
  const items: FormField[] = [
    { key:'name', label:t('common.name'), required:true, max:100 },
    { key:'code', label:t('common.code'), required:true, disabled:!!edit.value?.row?.builtIn, max:64 },
    { key:'status', label:t('common.status'), kind:'select', required:true, options:session.dicts.common_status?.map(o => ({ label:o.label, value:Number(o.value) })) },
  ]
  if (datasets) items.push(
    { key:'sourceType', label:t('insights.source'), required:true, kind:'select',
      options:sourceOptions.value, disabled:!!edit.value?.row?.builtIn },
    { key:'description', label:t('common.description'), max:500 },
  )
  else items.push({ key:'datasetId', label:t('reports.dataset'), kind:'select', required:true,
    options:selectOptions.value, help:choices.value.length ? undefined : t('wave.noAccess') })
  if (reports) for (const item of items) item.span = 12
  if (datasets) items.push({
    key:'columns', label:t('table.columns'), kind:'select', multiple:true, required:true,
    options:columnOptions.value, disabled:!form.value.sourceType,
    validate: value => Array.isArray(value) && selectedColumns(value)?.length === value.length
      ? '' : t('error.REPORT_DEFINITION_INVALID'),
  })
  else if (dataset.value) {
    items.push({ key:'plan', label:t('audit.reportEntity'), required:true, span:24,
      validate: value => dataset.value && validPlan(value as ReportQuery,dataset.value,reportLimits.data.value)
        ? '' : t('error.REPORT_DEFINITION_INVALID') })
  }
  return datasets && edit.value?.row?.builtIn ? items.filter(item=>item.key !== 'code') : items
})
function open(row?: Row, grants = false) {
  if (!manage.value || (row && retired(row))) return
  void perform(async () => {
    const detail = row ? await request(path + '/' + row.id) : undefined
    if (detail && retired(detail)) throw new Error(t('error.PRINT_RETIRED'))
    if (datasets && !grants && !await sources.load()) return
    if (print) bindings.value = await request<PrintSource[]>(path+'/bindings')
    if (grants) tenants.value = await request<DatasetTenant[]>(path + '/tenant-options')
    else if (!print && !datasets && !await options.load()) return
    if (reports && detail && !options.data.value?.datasets?.some(item => item.id === detail.datasetId)) {
      MessagePlugin.warning(t('wave.noAccess'))
      return
    }
    failure.value = undefined
    edit.value = { row:detail, grants }
    if (print) return
    if (grants) {
      form.value = { tenantIds:[...detail!.grantedTenantIds] }
      return
    }
    form.value = detail ? {
      name:detail.name, code:detail.code, status:detail.status,
      ...(datasets ? {sourceType:detail.sourceType, description:detail.description} : {datasetId:detail.datasetId}),
    } : { status:initialStatus(session.dicts.common_status) }
    if (detail && datasets) {
      try { form.value.columns = selectedColumns(JSON.parse(detail.columnsJson)) }
      catch { form.value.columns = undefined }
    }
    if (detail && reports) form.value.plan = planForDataset(planOf(detail.configJson), dataset.value)
  })
}
function save() {
  if (!edit.value || !manage.value) return
  const { row, grants } = edit.value
  void perform(async () => {
    failure.value = undefined
    try {
      const url = path + (row ? '/' + row.id : '') + (grants ? '/grants' : '')
      const { columns, plan, ...values } = form.value
      const input = { ...values, status:form.value.status, version:row?.version }
      const body = grants ? { tenantIds:form.value.tenantIds } satisfies GrantInput
        : datasets ? { ...input, sourceType:form.value.sourceType, columnsJson:JSON.stringify(columns) } satisfies DatasetInput
        : { ...input, configJson:JSON.stringify(plan) } satisfies ReportInput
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
  if (!available) return MessagePlugin.warning(t('wave.noAccess'))
  results.value = { report, dataset:available, limits:reportLimits.data.value, orgs:options.data.value?.orgs ?? [] }
}
function run(report: Row) {
  void perform(async () => { if (await options.load()) showReport(report) })
}
function retire(row:Row) {
  if (!print || retired(row) || !manage.value) return
  void perform(async()=>{
    await request(path+'/'+row.id+'/retire',{method:'POST'})
    MessagePlugin.success(t('common.done'))
    await list.value?.load()
  },t('wave.retireConfirm',{name:row.name}))
}
function change(row: Row, publish = false) {
  if (!manage.value || retired(row) || (!publish && row.builtIn)) return
  void perform(async () => {
    const url = path + '/' + row.id
    if (publish) {
      const updated = await request(url + '/publish', { method:'POST' })
      MessagePlugin.success(t('printing.publishedVersion', { version:updated.publishedVersion }))
    } else await request(url, { method:'DELETE' })
    await list.value?.load()
  }, t(publish ? 'printing.publishQuestion' : 'common.confirmDelete', { name:row.name }))
}
const intro = computed(() => {
  if (reports && reportLimits.data.value) return t('wave.reportLimits', { ...reportLimits.data.value })
  if (print && printLimits.data.value) return t('wave.printLimits', { ...printLimits.data.value })
})
</script>
<template>
  <PagedRecords ref="list" :path="path" :title="title" :intro="intro" :labels="labels" :actions-width="print || manage ? 120 : 78">
    <template #feedback>
      <template v-if="reports">
        <ListQueryError :error="options.error.value" retryable @retry="options.load()" />
        <ListQueryError :error="reportLimits.error.value" retryable @retry="reportLimits.load()" />
        <Transition name="form-feedback">
          <t-alert v-if="options.data.value && !options.data.value.datasets?.length" class="mb-3" theme="warning" :message="t('wave.noAccess')" />
        </Transition>
      </template>
      <ListQueryError v-if="print" :error="printLimits.error.value" retryable @retry="printLimits.load()" />
      <ListQueryError v-if="datasets" :error="sources.error.value" retryable @retry="sources.load()" />
    </template>
    <template #header><t-button theme="primary" v-if="manage" :disabled="busy" @click="open()"><template #icon><Plus /></template>{{ t('common.add') }}</t-button></template>
    <template #status="{row,loading}">
      <RowStatusSwitch :value="row.status" :name="row.name" :writable="manage"
        :disabled="busy || loading || !row.id || retired(row)" :toggle="next => toggle(row,next)" />
    </template>
    <template #code="{row}">{{ datasets && row.builtIn ? '—' : row.code }}</template>
    <template #sourceType="{row}">{{ sourceName(row.sourceType) }}<small v-if="!session.isSystem" class="block muted">{{ settingSource(row) }}</small></template>
    <template #grantedTenantIds="{ row }">{{ isPublic(row) ? t('insights.public') : row.grantedTenantIds?.length || t('reports.notGranted') }}</template>
    <template #datasetId="{ row }">{{ datasetName(row.datasetId) }}</template>
    <template #lifecycle="{row}">
      <t-tag variant="light-outline" :theme="retired(row) || row.lifecycle==='DRAFT' ? 'default' : row.lifecycle==='PUBLISHED' ? 'success' : 'warning'">{{ t(retired(row)?'wave.RETIRED':'status.'+row.lifecycle,{},'—') }}</t-tag>
    </template>
    <template #paperSize="{row}"><SysDict code="print_paper_size" :model-value="row.paperSize" /></template>
    <template #orientation="{row}"><SysDict code="print_orientation" :model-value="row.orientation" /></template>
    <template #publishedVersion="{ row }">{{ row.publishedVersion || t('printing.unpublished') }}</template>
    <template #filters="{ filters }">
      <SysDict v-model="filters.status" mode="select" code="common_status" numeric clearable :placeholder="t('common.status')" :aria-label="t('common.status')" />
    </template>
    <template #actions="{ row }">
      <TableActionIcon v-if="datasets && !session.isSystem" action="restore" :label="t('workspace.reset')"
        :disabled="!canReset('report-datasets',row)" @click="restore('report-datasets',row,() => list?.load())" />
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
    <template v-if="datasets && !edit.grants && edit.row?.builtIn" #field-sourceType>
      <span>{{ sourceName(form.sourceType) }}</span>
    </template>
    <template #field-plan>
      <ReportDesigner v-if="reports && dataset" v-model="form.plan" :key="dataset.id!" :dataset="dataset" :limits="reportLimits.data.value"
        :orgs="options.data.value?.orgs ?? []" :pending="busy" />
    </template>
  </DynamicFormDialog>
  <ReportResults v-if="results" v-bind="results" @close="results = undefined" />
  <PrintSnapshot v-if="snapshot" v-bind="snapshot" @close="snapshot = undefined"
    @business="business={row:snapshot.row,version:$event}; snapshot=undefined" />
  <BusinessPrint v-if="business" v-bind="business" @close="business=undefined" />
</template>
