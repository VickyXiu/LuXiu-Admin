<script setup lang="ts">
import { onKeyStroke } from '@vueuse/core'
import { computed, ref, onDeactivated } from 'vue'
import { Button as TButton } from 'tdesign-vue-next'
import { ChevronDownIcon, DownloadIcon as Download, RefreshIcon as Refresh, FilterIcon as Filter, FullscreenIcon as FullScreen, FullscreenExitIcon as ScaleToOriginal } from 'tdesign-icons-vue-next'
import { hasOpenModal } from './PageOverlays'
import ColumnSettings from './LogColumnSettings.vue'
import { type TableTools } from '../hooks/useTableTools'
import { request, saveBlob, type Row } from '../utils/apiClient'
import { t } from '../modules/configuration/composables/localeStore'
import { useRequestError } from '../hooks/useRequestError'

const showRequestError = useRequestError()

const props = defineProps<{ tools: TableTools; loading?: boolean; filters?: Row; filename?: string }>()
const emit = defineEmits<{ refresh: [] }>()
const exporting = ref(false)
const zoomLabel = computed(() => t(props.tools.fullscreen ? 'workspace.restore' : 'workspace.maximize'))
onKeyStroke('Escape', event => {
  if (!event.defaultPrevented && !hasOpenModal()) props.tools.fullscreen = false
})
onDeactivated(() => { props.tools.fullscreen = false })
const searchLabel = computed(() => t(props.tools.showFilters ? 'table.hideFilters' : 'table.showFilters'))

async function download() {
  const { path, canExport } = props.tools
  if (!canExport || exporting.value) return
  exporting.value = true
  try {
    const options = { blob: true, query: { ...props.filters } }
    const blob = await request<Blob>(path + '/export', options)
    if (!blob.size || blob.type.includes('json') || blob.type.startsWith('text/')) throw new Error(t('client.failed'))
    saveBlob(blob, (props.filename || t('table.exportExcel')) + '.xlsx')
  } catch (e) {
    showRequestError(e)
  } finally { exporting.value = false }
}
</script>

<template>
  <div class="table-tools">
    <t-button theme="default" variant="outline" v-if="tools.canExport" :loading="exporting" @click="download"><template #icon><Download /></template>{{ t('table.exportExcel') }}</t-button>
    <div class="tools-controls">
      <t-button theme="default" variant="outline" :aria-label="searchLabel" :title="searchLabel" :aria-expanded="tools.showFilters"
        @click="tools.showFilters = !tools.showFilters"><template #icon><Filter /></template>
        {{ searchLabel }}<ChevronDownIcon class="filter-chevron" aria-hidden="true" />
      </t-button>
      <ColumnSettings v-if="tools.columns.length" compact sortable :columns="tools.columns" @move="tools.move" @toggle="tools.toggle" @reset="tools.reset" />
      <t-button theme="default" variant="outline" :aria-label="zoomLabel"
        :aria-pressed="tools.fullscreen" :class="{ 'table-maximized':tools.fullscreen }"
        @click="tools.fullscreen = !tools.fullscreen"><template #icon><component :is="tools.fullscreen ? ScaleToOriginal : FullScreen" /></template>{{ zoomLabel }}</t-button>
      <t-button theme="default" variant="outline" :title="t('common.refresh')" :aria-label="t('common.refresh')" :loading="loading" @click="emit('refresh')"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    </div>
  </div>
</template>

<style scoped>
.table-tools, .tools-controls { display: inline-flex; align-items: center; gap: 4px; flex-wrap: wrap; }
.table-tools { min-inline-size: 0; max-inline-size: 100%; }
.tools-controls { max-width:100%; min-width:0 }
.tools-controls :deep(.t-button) { padding-inline: 8px; margin: 0; }
@media (max-width: 720px) {
  .tools-controls :deep(.t-button) { padding-inline:4px; font-size:var(--td-font-size-body-small); }
  .tools-controls :deep(.filter-chevron) { display:none }
}
@media (max-width: 520px) {
  .tools-controls:lang(en):has(> :nth-child(4)) {
    display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); width:100%;
  }
  .tools-controls:lang(en) :deep(.t-button) { white-space:normal; height:auto; min-height:32px; line-height:1.35 }
}
</style>
