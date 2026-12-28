<script setup lang="ts">
import { computed } from 'vue'
import { ElTooltip } from 'element-plus'
import { t } from '../localization/messages'
import { logDisplayValue } from './logPresentation'
import TaskResult from './TaskResult.vue'

const props = defineProps<{ message?: string | null; detailed?: boolean }>()
const labels: Record<string, string> = {
  tenantId: 'space.tenant', tenantName: 'space.tenant', traceId: 'audit.traceId',
  enabledCount: 'status.ENABLED', disabledCount: 'status.DISABLED', expiring30DaysCount: 'expiry.EXPIRING_30D',
  expiring7DaysCount: 'expiry.EXPIRING_7D', expiredCount: 'expiry.EXPIRED', updatedTodayCount: 'expiry.UPDATED_TODAY',
  asOfTime: 'insights.time', timeZone: 'common.timeZone', auditCount: 'task.auditCount', runtimeCount: 'task.runtimeCount',
  archivedAt: 'task.archivedAt', openApiCount: 'task.openApiCount', taskCount: 'task.taskCount',
}
const result = computed(() => {
  const text = props.message?.trim()
  if (!text?.startsWith('{')) return
  let data: Record<string, unknown>
  try { data = JSON.parse(text, logDisplayValue) } catch { return }
  const entries = Object.entries(data)
  if (!entries.length) return
  const summary = entries.slice(0, 2).map(([key, value]) => {
    const label = Object.hasOwn(labels, key) ? t(labels[key]) : key
    const display = typeof value === 'boolean' ? t(value ? 'common.yes' : 'common.no')
      : value && typeof value === 'object' ? '…' : value ?? '—'
    return label + ' ' + display
  }).join(' · ')
  return { summary: summary + (entries.length > 2 ? ' …' : ''), full: JSON.stringify(data, null, 2) }
})
</script>

<template>
  <TaskResult v-if="!result" :status="message" />
  <pre v-else-if="detailed" class="task-json">{{ result.full }}</pre>
  <el-tooltip v-else placement="top" transition="el-zoom-in-bottom" :show-after="150" :enterable="true">
    <template #content><pre class="task-json">{{ result.full }}</pre></template>
    <span class="task-summary" tabindex="0">{{ result.summary }}</span>
  </el-tooltip>
</template>

<style scoped>
.task-summary { display:block; overflow:hidden; white-space:nowrap; text-overflow:ellipsis; cursor:help }
.task-json { max-width:min(480px,78vw); max-height:40vh; overflow:auto; white-space:pre-wrap; overflow-wrap:anywhere; margin:0; font:13px/1.55 monospace }
</style>
