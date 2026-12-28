<script setup lang="ts">
import { Close, Printer, View } from '@element-plus/icons-vue'
import { onMounted, ref, shallowRef, watch } from 'vue'
import { ElButton, ElInput, ElInputNumber } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import ListQueryError from '../../components/ListQueryError.vue'
import { displayError, request } from '../../utils/apiClient'
import { t } from '../localization/messages'
import type { DatasetOption, PrintTemplateVersion, PrintTemplateVersionPage, PrintRender, RenderInput,
  ReportDefinition, ReportOptions, ReportOrg, ReportLimits, PrintTemplate } from '../../types/v1.generated'
import HiprintFrame from '../printing/components/HiprintFrame.vue'
import ReportCriteria from './ReportCriteria.vue'
import { criteria, filterValues, planOf } from './reportPlan'

const props = defineProps<{row:PrintTemplate; version?:PrintTemplateVersion}>()
defineEmits<{close:[]}>()
const typeName:Record<string,string> = { user:'organization.userDetail.title', org:'imports.departments', notice:'notice.detail.title', file:'settings.files', oa:'oa.printSource' }
const url = '/print-templates/'+props.row.id
const snapshot = shallowRef<PrintTemplateVersion>()
const result = shallowRef<PrintRender>()
const ready = ref(false)
const frame = ref<InstanceType<typeof HiprintFrame>>()
const limits = shallowRef<ReportLimits>()
const dataset = shallowRef<DatasetOption>()
const orgs = shallowRef<ReportOrg[]>()
const recordId = ref('')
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
    if (!/^[1-9]\d{0,18}$/.test(recordId.value)) return error.value=t('error.PRINT_BINDING_INVALID')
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
  <PageDialog :model-value="true" :title="row.name+' · '+t('wave.businessPrint')" width="min(1050px,96vw)" @close="$emit('close')">
    <ListQueryError :error="error" :retryable="!snapshot" @retry="prepare" />
    <p v-if="!snapshot && busy">{{ t('common.loading') }}</p>
    <template v-if="snapshot">
      <p>{{ t('printing.version') }} · {{ snapshot.versionNo }}　{{ t('wave.printHint') }}</p>
      <template v-if="snapshot.binding?.type==='report'">
        <ReportCriteria v-model="filters" :dataset="dataset" :orgs="orgs" :disabled="busy" />
        <div class="numbers">
          <label>{{ t('wave.reportPage') }} <el-input-number v-model="page" :precision="0" :min="1" :disabled="busy" /></label>
          <label>{{ t('wave.reportSize') }} <el-input-number v-model="size" :precision="0" :min="1" :max="limits?.maxPageSize" :disabled="busy" /></label>
        </div>
        <small v-if="result">{{ t('wave.printCount',{rows:Array.isArray(result.printData?.rows) ? result.printData.rows.length : 0,total:result.total}) }}</small>
      </template>
      <label v-else-if="snapshot.binding?.type">{{ t(typeName[snapshot.binding.type]) }} · {{ t(snapshot.binding.type === 'oa' ? 'oa.recordId' : 'wave.recordId') }}
        <el-input v-model.trim="recordId" inputmode="numeric" maxlength="19" :disabled="busy" @keyup.enter="render" />
      </label>
      <HiprintFrame v-if="result?.layoutJson && result.printData" ref="frame" :layout-json="result.layoutJson"
        :print-data="result.printData" @ready="ready=true" @error="error=$event" />
    </template>
    <template #footer>
      <el-button :icon="Close" @click="$emit('close')">{{ t('common.close') }}</el-button>
      <el-button :icon="View" :disabled="!snapshot" :loading="busy" @click="render">{{ t('wave.render') }}</el-button>
      <el-button :icon="Printer" type="primary" :disabled="!ready || !result" @click="print">{{ t('printing.print') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.numbers {display:flex; flex-wrap:wrap; gap:10px; margin:10px 0}
.print-frame {margin-top:12px}
</style>
