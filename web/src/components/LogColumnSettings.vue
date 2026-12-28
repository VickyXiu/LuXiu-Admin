<script setup lang="ts">
import { t } from '../modules/localization/locale'
import { ElButton, ElButtonGroup, ElCheckbox, ElPopover } from 'element-plus'
/** 组件 --> 调整表格可选列的显隐和顺序。 */
import { ArrowDown, ArrowUp, RefreshRight, Setting } from '@element-plus/icons-vue'
import type { TableColumn } from '../hooks/useColumnPreferences'
import { onDeactivated, ref } from 'vue'

defineProps<{ columns: readonly (TableColumn & { visible: boolean })[]; compact?: boolean; sortable?: boolean }>()
const open = ref(false)
onDeactivated(() => { open.value = false })
const emit = defineEmits<{
  toggle: [id: string, visible: boolean]
  move: [id: string, offset: -1 | 1]
  reset: []
}>()
</script>

<template>
  <el-popover v-model:visible="open" placement="bottom-end" trigger="click" transition="el-zoom-in-top" :width="340" :teleported="true">
    <template #reference>
      <el-button :icon="Setting" :title="t('table.columns')" :aria-label="t('table.columns')" :aria-expanded="open">
        {{ t('table.columns') }}
      </el-button>
    </template>
    <ul class="column-settings" :aria-label="t(compact ? 'table.columns' : 'table.columnList')">
      <li v-for="(column, index) in columns" :key="column.id">
        <el-checkbox :model-value="column.visible" @change="emit('toggle', column.id, $event === true)">
          {{ column.label }}
        </el-checkbox>
        <el-button-group v-if="!compact || sortable">
          <el-button
            :aria-label="t('table.moveUp', {name:column.label})"
            :disabled="index === 0"
            :icon="ArrowUp"
            @click="emit('move', column.id, -1)">{{ t('common.moveUp') }}</el-button>
          <el-button
            :aria-label="t('table.moveDown', {name:column.label})"
            :disabled="index === columns.length - 1"
            :icon="ArrowDown"
            @click="emit('move', column.id, 1)">{{ t('common.moveDown') }}</el-button>
        </el-button-group>
      </li>
    </ul>
    <el-button :icon="RefreshRight" text type="primary" @click="emit('reset')">{{ t(compact ? 'table.resetColumns' : 'dashboard.reset') }}</el-button>
  </el-popover>
</template>

<style scoped>
.column-settings {
  display: grid;
  gap: 4px;
  max-height: min(22rem, 50vh);
  margin: 0;
  padding: 0 0 4px;
  overflow-y: auto;
  list-style: none;
}

.column-settings li {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.column-settings :deep(.el-checkbox) {
  min-width: 0;
  margin: 0;
  white-space: normal;
}

.column-settings :deep(.el-checkbox__label) { overflow-wrap: anywhere; }

.column-settings :deep(.el-button) { padding-inline: 6px; font-size: 12px; }
.column-settings :deep(.el-button-group) {
  flex-shrink: 0;
}
</style>
