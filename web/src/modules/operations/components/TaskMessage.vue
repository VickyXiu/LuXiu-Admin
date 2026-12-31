<script setup lang="ts">
import { Tooltip as TTooltip } from 'tdesign-vue-next'
import { computed } from 'vue'
import { t } from '../../configuration/composables/messageStore'
import { logDateTime, logDisplayValue, taskOutcome } from '../model/logPresentation'
import TaskResult from './TaskResult.vue'

const props = defineProps<{ message?: string | null; status?: string | null; detailed?: boolean }>()
const labels: Record<string, string> = {
  tenantId: 'space.tenant', tenantName: 'space.tenant', traceId: 'audit.traceId',
  enabledCount: 'status.ENABLED', disabledCount: 'status.DISABLED', expiring30DaysCount: 'expiry.EXPIRING_30D',
  expiring7DaysCount: 'expiry.EXPIRING_7D', expiredCount: 'expiry.EXPIRED', updatedTodayCount: 'expiry.UPDATED_TODAY',
  asOfTime: 'insights.time', timeZone: 'common.timeZone', auditCount: 'task.auditCount', runtimeCount: 'task.runtimeCount',
  archivedAt: 'task.archivedAt', openApiCount: 'task.openApiCount', taskCount: 'task.taskCount',
}
const redundant = computed(() => {
  const status = taskOutcome(props.status)
  return status && taskOutcome(props.message?.trim())?.label === status.label
})
const result = computed(() => {
  const text = props.message?.trim()
  if (!text?.startsWith('{')) return
  let data: Record<string, unknown>
  try { data = JSON.parse(text, logDisplayValue) } catch { return }
  const entries = Object.entries(data)
  if (!entries.length) return
  const lines = entries.map(([key, value]) => {
    const label = Object.hasOwn(labels, key) ? t(labels[key]) : t('common.message')
    const display = typeof value === 'boolean' ? t(value ? 'common.yes' : 'common.no')
      : value && typeof value === 'object' ? '…' : logDateTime(value) ?? value ?? '—'
    return label + ' ' + display
  })
  return {
    summary:lines.slice(0,2).join(' · ') + (lines.length > 2 ? ' …' : ''),
    description:lines.join('\n'), full:JSON.stringify(data, null, 2),
  }
})
</script>

<template>
  <template v-if="!result"><TaskResult v-if="!redundant" :status="message" /></template>
  <pre v-else-if="detailed" class="task-json">{{ result.full }}</pre>
  <t-tooltip v-else placement="top" :delay="150" destroy-on-close>
    <template #content><span class="whitespace-pre-line wrap-anywhere">{{ result.description }}</span></template>
    <span class="task-summary" tabindex="0">{{ result.summary }}</span>
  </t-tooltip>
</template>

<style scoped>
.task-summary { display:block; overflow:hidden; white-space:nowrap; text-overflow:ellipsis; cursor:help }
.task-json { max-width:min(480px,78vw); max-height:40vh; overflow:auto; white-space:pre-wrap; overflow-wrap:anywhere; margin:0; font:13px/1.55 monospace }
</style>
