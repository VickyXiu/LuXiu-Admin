<script setup lang="ts">
import { ElButton, ElIcon, ElTooltip } from 'element-plus'
import { RouterLink, type RouteLocationRaw } from 'vue-router'
import { isDanger, tableActionTooltip, tableIcons, type TableAction } from './tableActions'

defineProps<{ action: TableAction; label: string; disabled?: boolean; hint?: string; to?: RouteLocationRaw }>()
defineEmits<{ click: [event: MouseEvent] }>()
</script>

<template>
  <el-tooltip v-bind="tableActionTooltip" :content="hint || label">
    <span class="table-action-wrap">
      <RouterLink v-if="to && !disabled" class="table-action" :to="to" :aria-label="label">
        <el-icon aria-hidden="true"><component :is="tableIcons[action]" /></el-icon>
      </RouterLink>
      <el-button text :icon="tableIcons[action]" v-else class="table-action" :class="{ 'danger-action': isDanger(action) }"
        :aria-label="label" :disabled="disabled" @click="$emit('click', $event)" />
    </span>
  </el-tooltip>
</template>
