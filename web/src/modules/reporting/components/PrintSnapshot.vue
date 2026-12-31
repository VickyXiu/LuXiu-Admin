<script setup lang="ts">
import PrintRecordPicker from './PrintRecordPicker.vue'
import SysDict from '../../../components/SysDict.vue'
import { Button as TButton, Textarea as TTextarea } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { ArrowLeftIcon, CloseIcon as Close, PrintIcon as Printer, BrowseIcon as View } from 'tdesign-icons-vue-next'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { ref, shallowRef } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { dateTime } from '../../../utils/displayFormatters'
import { displayError, request, type Row } from '../../../utils/apiClient'
import type { PrintPreview, PrintTemplateVersion, PreviewInput } from '../../../types/v1.generated'
import HiprintFrame from './HiprintFrame.vue'
import { t } from '../../configuration/composables/messageStore'

const props = defineProps<{ row: Row; history: boolean }>()
defineEmits<{ close: []; business:[version:PrintTemplateVersion] }>()
const url = '/print-templates/' + props.row.id
const { rows, error: historyError, load, size, total, page, changeSize, emptyText } =
  usePaginatedQuery<PrintTemplateVersion>(() => url + '/versions')
const snapshot = shallowRef<Required<PrintPreview>>()
const loading = ref(false)
const error = ref('')
const sample = ref('')
const recordId = ref<string>()
const version = shallowRef<PrintTemplateVersion>()
const output = ref<InstanceType<typeof HiprintFrame>>()
const ready = ref(false)
function showVersion(item?: PrintTemplateVersion) {
  invalidate()
  version.value = item
  if (item && !item.layoutJson) error.value = t('printing.unsupported')
}
function invalidate() {
  snapshot.value = undefined
  ready.value = false
  error.value = ''
}
async function preview() {
  if (loading.value) return
  invalidate()
  const text = sample.value.trim()
  let sampleData: PreviewInput['sampleData']
  if (text && props.row.binding?.type !== 'oa') {
    try {
      sampleData = JSON.parse(text)
      if (!sampleData || Array.isArray(sampleData) || typeof sampleData !== 'object') throw new SyntaxError()
    } catch {
      error.value = t('insights.json')
      return
    }
  }
  loading.value = true
  try {
    const body: PreviewInput = { sampleData, layoutJson:props.row.layoutJson, ...(recordId.value && { recordId:recordId.value }) }
    const result = await request<Required<PrintPreview>>(url + '/preview', { method:'POST', body })
    if (!result?.layoutJson || !result.printData) throw new Error(t('printing.unsupported'))
    snapshot.value = result
  } catch (e) { error.value = displayError(e as Error) }
  finally { loading.value = false }
}
if (props.history) void load()
</script>
<template>
  <PageDialog class="print-preview-dialog" :model-value="true" :title="row.name + ' · ' + t(history && !version ? 'insights.history' : 'common.preview')" width="min(850px,96vw)" @close="$emit('close')">
    <template v-if="history && !version">
      <ListQueryError :error="historyError" retryable @retry="load()" />
      <AdaptiveTable :data="rows" row-key="id" :empty-text="emptyText" data-card-below="680">
        <RecordColumn col-key="versionNo" :title="t('printing.version')" />
        <RecordColumn :title="t('insights.publishedAt')" min-width="165">
          <template #default="{ row: item }">{{ dateTime(item.publishedAt) }}</template>
        </RecordColumn>
        <RecordColumn col-key="publishedByName" :title="t('insights.publishedBy')" />
        <RecordColumn fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')" width="90">
          <template #default="{ row: item }">
            <TableActionIcon action="preview" :label="t('common.preview')" @click="showVersion(item)" />
            <TableActionIcon action="print" :label="t('wave.businessPrint')" v-if="item.id && row.lifecycle!=='RETIRED' && row.status===1 && row.publishedVersion" @click="$emit('business',item)" />
          </template>
        </RecordColumn>
      </AdaptiveTable>
      <ListPagination :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
    </template>
    <template v-else>
      <div class="print-inputs grid min-w-0 grid-cols-1 gap-3">
        <ListQueryError :error="error" :retryable="!history" @retry="preview" />
        <strong v-if="version">{{ t('printing.version') }} · {{ version.versionNo }}</strong>
        <template v-else>
          <PrintRecordPicker v-if="row.binding?.type && row.binding.type !== 'report'" v-model="recordId" :template-id="row.id"
            :source="row.binding.type" :disabled="loading" @update:model-value="invalidate" />
          <label v-if="row.binding?.type !== 'oa'" class="grid min-w-0 gap-1">
            {{ t('insights.sample') }}
            <t-textarea v-native-field v-model="sample" placeholder='{"title": "..."}' :autosize="{ minRows: 3, maxRows: 6 }" :disabled="loading" @change="invalidate" />
          </label>
          <p v-if="!snapshot && !error && !loading" class="muted flex flex-wrap items-center gap-1" role="status">
            <View aria-hidden="true" />{{ row.binding?.type === 'oa' ? t('oa.printHint') : t('wave.render') + ' · ' + row.name }}
          </p>
          <small v-if="snapshot"><SysDict code="print_paper_size" :model-value="snapshot.paperSize" /> · <SysDict code="print_orientation" :model-value="snapshot.orientation" /> · {{ dateTime(snapshot.previewedAt) }}</small>
        </template>
      </div>
      <HiprintFrame v-if="version?.layoutJson || (snapshot?.layoutJson && snapshot.printData)" ref="output"
        :key="version?.id" :layout-json="version?.layoutJson ?? snapshot!.layoutJson!" :print-data="history ? {} : snapshot!.printData!"
        @ready="ready=true" @error="error=$event" />
    </template>
    <template #footer>
      <t-button v-if="version" class="me-auto" theme="default" variant="outline" @click="showVersion()">
        <template #icon><ArrowLeftIcon /></template>{{ t('insights.history') }}
      </t-button>
      <t-button v-if="!history || version" theme="default" variant="outline" :disabled="!ready" @click="output?.print()"><template #icon><Printer /></template>{{ t('printing.print') }}</t-button>
      <t-button theme="default" variant="outline" @click="$emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <t-button theme="primary" v-if="!history" :loading="loading" @click="preview"><template #icon><View /></template>{{ t('common.preview') }}</t-button>
    </template>
  </PageDialog>
</template>
