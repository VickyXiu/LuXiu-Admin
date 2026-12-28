<script setup lang="ts">
import { onKeyStroke } from '@vueuse/core'
import { computed, ref, onDeactivated } from 'vue'
import { ElButton, ElIcon } from 'element-plus'
import { ArrowDown, Download, Refresh, Filter, FullScreen, ScaleToOriginal } from '@element-plus/icons-vue'
import ColumnSettings from './LogColumnSettings.vue'
import { type TableTools } from '../hooks/useTableTools'
import { request, saveBlob, type Row } from '../utils/apiClient'
import { t } from '../modules/localization/locale'
import { useRequestError } from '../hooks/useRequestError'

const showRequestError = useRequestError()

const props = defineProps<{ tools: TableTools; loading?: boolean; filters?: Row; filename?: string }>()
const emit = defineEmits<{ refresh: [] }>()
const exporting = ref(false)
const zoomLabel = computed(() => t(props.tools.fullscreen ? 'workspace.restore' : 'workspace.maximize'))
onKeyStroke('Escape', event => {
  if (!event.defaultPrevented && !document.querySelector('.el-overlay:not([style*="display: none"])')) props.tools.fullscreen = false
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
    <el-button v-if="tools.canExport" :loading="exporting" :icon="Download" @click="download">{{ t('table.exportExcel') }}</el-button>
    <div class="tools-controls">
      <el-button :icon="Filter" :aria-label="searchLabel" :title="searchLabel" :aria-expanded="tools.showFilters"
        @click="tools.showFilters = !tools.showFilters">
        {{ searchLabel }}<el-icon class="filter-chevron" aria-hidden="true"><ArrowDown /></el-icon>
      </el-button>
      <ColumnSettings v-if="tools.columns.length" compact :sortable="!tools.realm" :columns="tools.columns" @move="tools.move" @toggle="tools.toggle" @reset="tools.reset" />
      <el-button :icon="tools.fullscreen ? ScaleToOriginal : FullScreen" :aria-label="zoomLabel"
        :aria-pressed="tools.fullscreen" :class="{ 'table-maximized':tools.fullscreen }"
        @click="tools.fullscreen = !tools.fullscreen">{{ zoomLabel }}</el-button>
      <el-button :icon="Refresh" :title="t('common.refresh')" :aria-label="t('common.refresh')" :loading="loading" @click="emit('refresh')">{{ t('common.refresh') }}</el-button>
    </div>
  </div>
</template>

<style scoped>
.table-tools, .tools-controls { display: inline-flex; align-items: center; gap: 5px; flex-wrap: wrap; }
.table-tools { min-inline-size: 0; max-inline-size: 100%; }
.tools-controls { max-width:100%; min-width:0 }
.tools-controls :deep(.el-button) { padding-inline: 9px; margin: 0; }
@media (max-width: 720px) {
  .tools-controls :deep(.el-button) { padding-inline: 7px; font-size: 13px; }
}
</style>
