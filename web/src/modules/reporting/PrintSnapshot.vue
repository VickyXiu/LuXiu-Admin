<script setup lang="ts">
import { Close, Printer, View } from '@element-plus/icons-vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { ref, shallowRef } from 'vue'
import { ElButton, ElInput, ElTableColumn } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveTable from '../../components/AdaptiveTable'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { dateTime } from '../../utils/displayFormatters'
import { displayError, request, type Row } from '../../utils/apiClient'
import type { PrintPreview, PrintTemplateVersion, PreviewInput } from '../../types/v1.generated'
import HiprintFrame from '../printing/components/HiprintFrame.vue'
import { t } from '../localization/messages'

const props = defineProps<{ row: Row; history: boolean }>()
defineEmits<{ close: []; business:[version:PrintTemplateVersion] }>()
const url = '/print-templates/' + props.row.id
const { rows, error: historyError, load, size, total, page, changeSize, emptyText } =
  usePaginatedQuery<PrintTemplateVersion>(null, () => url + '/versions')
const snapshot = shallowRef<Required<PrintPreview>>()
const loading = ref(false)
const error = ref('')
const sample = ref('{}')
const recordId = ref('')
const version = shallowRef<PrintTemplateVersion>()
const output = ref<InstanceType<typeof HiprintFrame>>()
const ready = ref(false)
function invalidate() {
  snapshot.value = undefined
  ready.value = false
  error.value = ''
}
async function preview() {
  if (loading.value) return
  invalidate()
  loading.value = true
  try {
    const sampleData = props.row.binding?.type === 'oa' ? undefined : JSON.parse(sample.value)
    if (sampleData !== undefined && (!sampleData || Array.isArray(sampleData) || typeof sampleData !== 'object')) throw new SyntaxError()
    if (recordId.value && !/^[1-9]\d{0,18}$/.test(recordId.value)) throw new Error(t('error.PRINT_BINDING_INVALID'))
    snapshot.value = await request(url + '/preview', { method:'POST', body:{ sampleData, layoutJson:props.row.layoutJson, ...(recordId.value && { recordId:recordId.value }) } satisfies PreviewInput })
    if (!snapshot.value?.layoutJson || !snapshot.value.printData) throw new Error(t('printing.unsupported'))
  } catch (e) { error.value = e instanceof SyntaxError ? t('insights.json') : displayError(e as Error) }
  finally { loading.value = false }
}
if (props.history) void load()
else void preview()
</script>
<template>
  <PageDialog append-to-body :model-value="true" :title="row.name + ' · ' + t(history ? 'insights.history' : 'common.preview')" width="min(850px,96vw)" @close="$emit('close')">
    <ListQueryError :error="history ? historyError : error" retryable @retry="history ? load() : preview()" />
    <template v-if="history">
      <AdaptiveTable :data="rows" row-key="id" :empty-text="emptyText" data-card-below="680">
        <el-table-column prop="versionNo" :label="t('printing.version')" />
        <el-table-column :label="t('insights.publishedAt')" min-width="165">
          <template #default="{ row: item }">{{ dateTime(item.publishedAt) }}</template>
        </el-table-column>
        <el-table-column prop="publishedByName" :label="t('insights.publishedBy')" />
        <el-table-column :label="t('printing.layout')" min-width="220">
          <template #default="{ row: item }"><pre>{{ item.layoutJson }}</pre></template>
        </el-table-column>
        <el-table-column fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')" width="90">
          <template #default="{ row: item }">
            <TableActionIcon action="preview" :label="t('common.preview')" @click="ready=false; version = item" />
            <TableActionIcon action="print" :label="t('wave.businessPrint')" v-if="item.id && row.lifecycle!=='RETIRED' && row.status===1 && row.publishedVersion" @click="$emit('business',item)" />
          </template>
        </el-table-column>
      </AdaptiveTable>
      <ListPagination :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
    </template>
    <template v-else>
      <div class="form-grid">
        <label v-if="row.binding?.type && row.binding.type !== 'report'">{{ t(row.binding.type === 'oa' ? 'oa.recordId' : 'wave.recordId') }}
          <el-input v-model.trim="recordId" inputmode="numeric" :disabled="loading" @input="invalidate" />
        </label>
        <small v-if="row.binding?.type === 'oa'">{{ t('oa.printHint') }}</small>
        <label v-else>{{ t('insights.sample') }}<el-input v-model="sample" type="textarea" :rows="3" :disabled="loading" @input="invalidate" /></label>
      </div>
      <small v-if="snapshot">{{ snapshot.paperSize }} · {{ t('insights.' + snapshot.orientation) }} · {{ dateTime(snapshot.previewedAt) }}</small>
    </template>
    <strong v-if="version">{{ t('printing.version') }} · {{ version.versionNo }}</strong>
    <HiprintFrame v-if="version?.layoutJson || (snapshot?.layoutJson && snapshot.printData)" ref="output"
      :key="version?.id" :layout-json="version?.layoutJson ?? snapshot!.layoutJson!" :print-data="history ? {} : snapshot!.printData!"
      @ready="ready=true" @error="error=$event" />
    <template #footer>
      <el-button :icon="Printer" v-if="ready" @click="output?.print()">{{ t('printing.print') }}</el-button>
      <el-button :icon="Close" @click="$emit('close')">{{ t('common.close') }}</el-button>
      <el-button :icon="View" v-if="!history" type="primary" :loading="loading" @click="preview">{{ t('common.preview') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
pre { white-space:pre-wrap; overflow-wrap:anywhere; max-height:30vh; overflow:auto }
</style>
