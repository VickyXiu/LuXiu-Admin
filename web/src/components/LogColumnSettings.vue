<script setup lang="ts">
import { t } from '../modules/configuration/composables/localeStore'
import { Button as TButton, Checkbox as TCheckbox, Popup as TPopup } from 'tdesign-vue-next'
/** 组件 --> 调整表格可选列的显隐和顺序。 */
import { ChevronDownIcon as ArrowDown, ChevronUpIcon as ArrowUp, RefreshIcon as RefreshRight, SettingIcon as Setting } from 'tdesign-icons-vue-next'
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
  <t-popup v-model:visible="open" placement="bottom-right" trigger="click" :overlay-style="{ width: 'min(344px, calc(100dvw - 16px))' }">
    <t-button theme="default" variant="outline" :title="t('table.columns')" :aria-label="t('table.columns')" :aria-expanded="open"><template #icon><Setting /></template>
      {{ t('table.columns') }}
    </t-button>
    <template #content>
      <ul class="column-settings" :aria-label="t(compact ? 'table.columns' : 'table.columnList')">
        <li v-for="(column, index) in columns" :key="column.id">
          <t-checkbox :model-value="column.visible" @change="emit('toggle', column.id, $event === true)">
            {{ column.label }}
          </t-checkbox>
          <div class="ms-auto inline-flex flex-wrap gap-1" v-if="!compact || sortable">
            <t-button theme="default" variant="outline"
              :aria-label="t('table.moveUp', {name:column.label})"
              :disabled="index === 0"
              @click="emit('move', column.id, -1)"><template #icon><ArrowUp /></template>{{ t('common.moveUp') }}</t-button>
            <t-button theme="default" variant="outline"
              :aria-label="t('table.moveDown', {name:column.label})"
              :disabled="index === columns.length - 1"
              @click="emit('move', column.id, 1)"><template #icon><ArrowDown /></template>{{ t('common.moveDown') }}</t-button>
          </div>
        </li>
      </ul>
      <t-button theme="primary" variant="text" @click="emit('reset')"><template #icon><RefreshRight /></template>{{ t(compact ? 'table.resetColumns' : 'dashboard.reset') }}</t-button>
    </template>
  </t-popup>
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
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.column-settings :deep(.t-checkbox) {
  min-width: 0;
  margin: 0;
  white-space: normal;
}

.column-settings :deep(.t-checkbox__label) { overflow-wrap: anywhere; }

.column-settings :deep(.t-button) { padding-inline: 4px; font-size: var(--td-font-size-body-small); }
</style>
