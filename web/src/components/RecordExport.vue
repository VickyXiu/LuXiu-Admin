<script setup lang="ts">
import ExportDropdown from './ExportDropdown.vue'
import { useRecordAction } from '../hooks/useRecordAction'
import { request, saveBlob, type Row } from '../utils/apiClient'

const props = defineProps<{ path: string; name: string; filters: Row; disabled?: boolean; confirmation?: string }>()
const { busy, perform } = useRecordAction()
function download(format: 'xlsx' | 'csv') {
  if (props.disabled) return
  void perform(async () => {
    const filters = Object.fromEntries(Object.entries(props.filters).filter(([, value]) => value != null && value !== ''))
    const data = await request<Blob>(props.path, { method:'POST', body:{ ...filters, format }, blob:true })
    saveBlob(data, props.name + '.' + format)
  }, props.confirmation)
}
</script>
<template>
  <ExportDropdown :loading="busy" :disabled="disabled" @select="download" />
</template>
