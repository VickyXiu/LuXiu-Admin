<script setup lang="ts">
import PrintRecordPicker from './PrintRecordPicker.vue'
import { Button as TButton, InputNumber as TInputNumber } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { CloseIcon as Close, PrintIcon as Printer, BrowseIcon as View } from 'tdesign-icons-vue-next'
import { onMounted, ref, shallowRef, watch } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import ListQueryError from '../../../components/ListQueryError.vue'
import { displayError, request } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
import type { DatasetOption, PrintTemplateVersion, PrintTemplateVersionPage, PrintRender, RenderInput,
  ReportDefinition, ReportOptions, ReportOrg, ReportLimits, PrintTemplate } from '../../../types/v1.generated'
import HiprintFrame from './HiprintFrame.vue'
import ReportCriteria from './ReportCriteria.vue'
import { criteria, filterValues, planOf } from '../model/reportPlan'

const props = defineProps<{row:PrintTemplate; version?:PrintTemplateVersion}>()
defineEmits<{close:[]}>()
const url = '/print-templates/'+props.row.id
const snapshot = shallowRef<PrintTemplateVersion>()
const result = shallowRef<PrintRender>()
const ready = ref(false)
const frame = ref<InstanceType<typeof HiprintFrame>>()
const limits = shallowRef<ReportLimits>()
const dataset = shallowRef<DatasetOption>()
const orgs = shallowRef<ReportOrg[]>()
const recordId = ref<string>()
const filters = ref<Record<string,string>>({})
const page = ref(1)
const size = ref<number>()
const busy = ref(false)
const error = ref('')
function clear() {
  result.value = undefined
  ready.value = false
  error.value = ''
}
watch([recordId,filters,page,size],clear,{flush:'sync'})
async function prepare() {
  if (busy.value) return
  busy.value = true
  clear()
  try {
    if (props.row.lifecycle==='RETIRED') throw new Error(t('error.PRINT_RETIRED'))
    if (props.row.status!==1 || !props.row.publishedVersion) throw new Error(t('error.PRINT_NOT_PUBLISHED'))
    // A draft can be rebound after publication. Only use the immutable version for input selection.
    const version = props.version ?? (await request<PrintTemplateVersionPage>(url+'/versions',
      {query:{page:1,pageSize:1,sortOrder:'desc'}})).items?.[0]
    if (!version?.id) throw new Error(t('error.PRINT_NOT_PUBLISHED'))
    if (version.binding?.type==='report') {
      const [report,options,budget] = await Promise.all([
        request<ReportDefinition>('/reports/'+version.binding.reportId),
        request<ReportOptions>('/reports/options'), request<ReportLimits>('/reports/limits'),
      ])
      dataset.value = options.datasets?.find(d=>d.id===report.datasetId)
      if (!dataset.value) throw new Error(t('wave.noAccess'))
      orgs.value = options.orgs ?? []
      filters.value = filterValues(planOf(report.configJson ?? undefined))
      limits.value = budget
      size.value = budget.defaultPageSize
    }
    snapshot.value = version
  } catch(e) { error.value=displayError(e as Error) }
  finally { busy.value=false }
}
onMounted(prepare)
async function render() {
  if (busy.value || !snapshot.value || props.row.lifecycle==='RETIRED') return
  clear()
  const {binding,id:versionId} = snapshot.value
  const body:RenderInput = {versionId}
  if (binding?.type==='report') {
    if (!page.value || !size.value) return error.value=t('parameters.selectValid')
    body.query = {page:page.value,pageSize:size.value,filters:criteria(filters.value)}
  } else if (binding?.type) {
    if (!recordId.value) return error.value=t('error.PRINT_BINDING_INVALID')
    body.recordId = recordId.value
  }
  busy.value=true
  try {
    const data = await request<PrintRender>(url+'/render',{method:'POST',body})
    if (!data.layoutJson || !data.printData || data.versionId!==versionId || data.templateId!==props.row.id) throw new Error(t('client.failed'))
    result.value = data
  } catch(e) { error.value=displayError(e as Error) }
  finally { busy.value=false }
}
function print() {
  if (ready.value && result.value && props.row.lifecycle!=='RETIRED') frame.value?.print()
}
</script>
<template>
  <PageDialog class="print-preview-dialog" :model-value="true" :title="row.name+' · '+t('wave.businessPrint')" width="min(1050px,96vw)" @close="$emit('close')">
    <div class="print-inputs grid min-w-0 grid-cols-1 gap-3">
      <ListQueryError :error="error" :retryable="!snapshot" @retry="prepare" />
      <p v-if="!snapshot && busy">{{ t('common.loading') }}</p>
      <template v-if="snapshot">
        <p>{{ t('printing.version') }} · {{ snapshot.versionNo }} · {{ t('wave.printHint') }}</p>
        <template v-if="snapshot.binding?.type==='report'">
          <ReportCriteria v-model="filters" :dataset="dataset" :orgs="orgs" :disabled="busy" />
          <div class="flex min-w-0 flex-wrap gap-3">
            <label class="inline-flex min-w-0 flex-wrap items-center gap-2">{{ t('wave.reportPage') }} <t-input-number v-native-field v-model="page" :decimal-places="0" :min="1" :disabled="busy" /></label>
            <label class="inline-flex min-w-0 flex-wrap items-center gap-2">{{ t('wave.reportSize') }} <t-input-number v-native-field v-model="size" :decimal-places="0" :min="1" :max="limits?.maxPageSize" :disabled="busy" /></label>
          </div>
          <small v-if="result">{{ t('wave.printCount',{rows:Array.isArray(result.printData?.rows) ? result.printData.rows.length : 0,total:result.total}) }}</small>
        </template>
        <PrintRecordPicker v-else-if="snapshot.binding?.type" v-model="recordId" :template-id="row.id!"
          :version-id="snapshot.id" :source="snapshot.binding.type" :disabled="busy" />
      </template>
    </div>
    <HiprintFrame v-if="result?.layoutJson && result.printData" ref="frame" :layout-json="result.layoutJson"
        :print-data="result.printData" @ready="ready=true" @error="error=$event" />
    <template #footer>
      <t-button theme="default" variant="outline" @click="$emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <t-button theme="default" variant="outline" :disabled="!snapshot || (!!snapshot.binding?.type && snapshot.binding.type !== 'report' && !recordId)" :loading="busy" @click="render"><template #icon><View /></template>{{ t('wave.render') }}</t-button>
      <t-button theme="primary" :disabled="!ready || !result" @click="print"><template #icon><Printer /></template>{{ t('printing.print') }}</t-button>
    </template>
  </PageDialog>
</template>
