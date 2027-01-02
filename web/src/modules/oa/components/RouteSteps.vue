<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Tag as TTag, Timeline as TTimeline, TimelineItem as TTimelineItem } from 'tdesign-vue-next'
import type { OaPerson, OaRouteStep } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'

defineProps<{steps:OaRouteStep[]}>()
const people=(items:OaPerson[])=>items.map(item=>readableOaName(item.id,item.name) || '—').join(' / ')
</script>
<template>
  <t-timeline class="route-chain">
    <t-timeline-item v-for="(step,index) in steps" :key="step.nodeKey || index" dot-color="primary">
      <strong>{{ readableOaName(step.nodeKey,step.name) || t('oa.node.'+step.type, {}, '—') }}</strong>
      <t-tag variant="light-outline" theme="primary" v-if="step.mode">{{ t((step.type==='SUB_PROCESS'?'oa.sub.':'oa.mode.')+step.mode, {}, '—') }}</t-tag>
      <div v-if="step.approvers?.length">{{ t('oa.approver') }} · {{ people(step.approvers) }}</div>
      <div v-if="step.autoApproved?.length">{{ t('oa.timeout.AUTO_APPROVE') }} · {{ people(step.autoApproved) }}</div>
      <div v-if="step.autoSkipped?.length">{{ t('oa.autoSkip') }} · {{ people(step.autoSkipped) }}</div>
      <div v-if="step.copies?.length">{{ t('oa.recipient') }} · {{ people(step.copies) }}</div>
      <div v-if="step.branches?.length">{{ step.branches.map(i=>t('oa.lane',{n:i+1})).join(' / ') }}</div>
      <RouteSteps v-if="step.children?.length" :steps="step.children" />
    </t-timeline-item>
  </t-timeline>
</template>
<style scoped>
.route-chain { margin:16px 0 0; padding-inline-start:0; overflow-wrap:anywhere; line-height:1.6 }
.route-chain .t-timeline-item { min-height:0 }
.route-chain :deep(.t-timeline-item__content) { min-width:0 }
.route-chain .t-timeline-item:last-child { padding-bottom:0 }
strong { margin-inline-end:8px }
.route-chain div { color:var(--td-text-color-secondary); font-size:var(--td-font-size-body-small) }
</style>
