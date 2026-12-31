<script setup lang="ts">
import { computed, h } from 'vue'
import { ChevronDownIcon, FileCsvIcon, FileExcelIcon, DownloadIcon } from 'tdesign-icons-vue-next'
import { Button as TButton, Dropdown as TDropdown } from 'tdesign-vue-next'
import { t } from '../modules/configuration/composables/messageStore'

const props = defineProps<{
  loading?: boolean
  disabled?: boolean
  label?: string
  excelLabel?: string
  csvLabel?: string
}>()
const emit = defineEmits<{ select: [format: 'xlsx' | 'csv'] }>()
const blocked = computed(() => props.disabled || props.loading)
function select(format: 'xlsx' | 'csv') {
  if (!blocked.value) emit('select', format)
}
const options = computed(() => [
  { value: 'xlsx', content: props.excelLabel ?? t('sheets.excel'), prefixIcon: () => h(FileExcelIcon), onClick: () => select('xlsx') },
  { value: 'csv', content: props.csvLabel ?? t('reports.export'), prefixIcon: () => h(FileCsvIcon), onClick: () => select('csv') },
])
</script>

<template>
  <t-dropdown max-column-width="var(--lx-dropdown-width)" trigger="click" :disabled="blocked" :options="options" :popup-props="{ overlayClassName: 'export-menu' }">
    <t-button theme="default" variant="outline" :loading="loading" :disabled="blocked">
      <template #icon><DownloadIcon /></template>
      {{ label ?? t('common.export') }}<ChevronDownIcon />
    </t-button>
  </t-dropdown>
</template>
