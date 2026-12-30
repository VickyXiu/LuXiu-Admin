<script setup lang="ts">
import { Button as TButton, Tooltip as TTooltip } from 'tdesign-vue-next'
import { RouterLink, type RouteLocationRaw } from 'vue-router'
import { isDanger, tableActionTooltip, tableIcons, useTableActionTooltip, type TableAction } from './tableActions'

defineProps<{ action: TableAction; label: string; disabled?: boolean; hint?: string; to?: RouteLocationRaw }>()
defineEmits<{ click: [event: MouseEvent] }>()
const { visible, overlayInnerClassName, onVisibleChange, triggerEvents } = useTableActionTooltip()
</script>

<template>
  <t-tooltip v-bind="tableActionTooltip" :overlay-inner-class-name="overlayInnerClassName"
    :content="hint || label" :visible="visible" @visible-change="onVisibleChange">
    <span class="table-action-wrap" v-bind="triggerEvents">
      <RouterLink v-if="to && !disabled" :to="to" custom v-slot="{ href, navigate }">
        <t-button variant="text" theme="default" class="table-action" :href="href" :aria-label="label" @click="navigate">
          <template #icon><component :is="tableIcons[action]" /></template>
          <span class="sr-only">{{ label }}</span>
        </t-button>
      </RouterLink>
      <t-button v-else variant="text" theme="default" class="table-action" :class="{ 'danger-action': isDanger(action) }"
        :aria-label="label" :disabled="disabled" @click="$emit('click', $event)">
        <template #icon><component :is="tableIcons[action]" /></template>
        <span class="sr-only">{{ label }}</span>
      </t-button>
    </span>
  </t-tooltip>
</template>
