<script setup lang="ts">
import { ElTag, ElTimeline, ElTimelineItem } from 'element-plus'
import type { OaPerson, OaRouteStep } from '../../types/v1.generated'
import { t } from '../localization/messages'

defineProps<{steps:OaRouteStep[]}>()
const people=(items:OaPerson[])=>items.map(item=>item.name || '—').join(' / ')
</script>
<template>
  <el-timeline class="route-chain">
    <el-timeline-item v-for="(step,index) in steps" :key="step.nodeKey || index" type="primary" hollow hide-timestamp>
      <strong>{{ step.name || t('oa.node.'+step.type) }}</strong>
      <el-tag v-if="step.mode" size="small">{{ t((step.type==='SUB_PROCESS'?'oa.sub.':'oa.mode.')+step.mode) }}</el-tag>
      <div v-if="step.approvers?.length">{{ t('oa.approver') }} · {{ people(step.approvers) }}</div>
      <div v-if="step.autoApproved?.length">{{ t('oa.timeout.AUTO_APPROVE') }} · {{ people(step.autoApproved) }}</div>
      <div v-if="step.autoSkipped?.length">{{ t('oa.autoSkip') }} · {{ people(step.autoSkipped) }}</div>
      <div v-if="step.copies?.length">{{ t('oa.recipient') }} · {{ people(step.copies) }}</div>
      <div v-if="step.branches?.length">{{ step.branches.map(i=>t('oa.lane',{n:i+1})).join(' / ') }}</div>
      <RouteSteps v-if="step.children?.length" :steps="step.children" />
    </el-timeline-item>
  </el-timeline>
</template>
<style scoped>
.route-chain { margin:14px 0 0; padding-inline-start:0; overflow-wrap:anywhere; line-height:1.6 }
.route-chain .el-timeline-item { padding-bottom:12px }
.route-chain :deep(.el-timeline-item__wrapper) { padding-inline-start:20px }
.route-chain .el-timeline-item:last-child { padding-bottom:0 }
strong { margin-inline-end:6px }
.route-chain div { color:var(--el-text-color-secondary); font-size:13px }
</style>
