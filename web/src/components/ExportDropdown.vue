<script setup lang="ts">
import { computed } from 'vue'
import { ArrowDown, Document, Download } from '@element-plus/icons-vue'
import { ElButton, ElDropdown, ElDropdownItem, ElDropdownMenu, ElIcon } from 'element-plus'
import { t } from '../modules/localization/messages'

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
</script>

<template>
  <el-dropdown trigger="click" popper-class="export-menu" :disabled="blocked" @command="select">
    <el-button :icon="Download" :loading="loading" :disabled="blocked">
      {{ label ?? t('common.export') }}<el-icon class="el-icon--right"><ArrowDown /></el-icon>
    </el-button>
    <template #dropdown>
      <el-dropdown-menu>
        <el-dropdown-item command="xlsx" :icon="Download" :disabled="blocked">{{ excelLabel ?? t('sheets.excel') }}</el-dropdown-item>
        <el-dropdown-item command="csv" :icon="Document" :disabled="blocked">{{ csvLabel ?? t('reports.export') }}</el-dropdown-item>
      </el-dropdown-menu>
    </template>
  </el-dropdown>
</template>

<style scoped>
.el-icon--right { margin-inline: 4px 0; }
:global(.el-dropdown__popper.export-menu .el-dropdown-menu__item) { gap: 4px; }
</style>
