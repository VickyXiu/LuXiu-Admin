<script setup lang="ts">
import { computed, defineAsyncComponent, ref } from 'vue'
import { ElTabPane, ElTabs, ElTimeline, ElTimelineItem } from 'element-plus'
import { Back, Check, Close, Connection, Lightning, Message, Promotion, Right, UserFilled } from '@element-plus/icons-vue'
import type { OaInstanceDetail } from '../../types/v1.generated'
import { dateTime } from '../../utils/displayFormatters'
import { t } from '../localization/messages'
import { actionLabel } from '../operations/logPresentation'
import StateTag from './StateTag.vue'
import Comments from './Comments.vue'
import RecordEvidence from './RecordEvidence.vue'
import type { Diagram } from './graph'

const FlowCanvas = defineAsyncComponent(() => import('./FlowCanvas.vue'))
const props = defineProps<{ detail: OaInstanceDetail; monitor?:boolean }>()
const emit = defineEmits<{draft:[dirty:boolean,busy:boolean]}>()
const tab = ref('track')
const graph = computed<Diagram>(() => {
  const projection = props.detail.flowGraph
  return {
    nodes:(projection?.nodes ?? []).flatMap(node => node.key && node.type && node.name ?
      [{key:node.key,type:node.type,name:node.name,status:node.status}] : []),
    edges:(projection?.edges ?? []).flatMap(edge => edge.sourceNodeId && edge.targetNodeId ?
      [{sourceNodeId:edge.sourceNodeId,targetNodeId:edge.targetNodeId}] : []),
  }
})
const names = computed(() => new Map(graph.value.nodes.map(node=>[node.key,node.name])))
const users = computed(() => {
  const names = new Map<string,string>()
  const {instance,records,tasks,copies} = props.detail
  if (instance?.initiatorId && instance.initiatorName) names.set(instance.initiatorId,instance.initiatorName)
  for (const item of tasks ?? []) if (item.assigneeId && item.assigneeName) names.set(item.assigneeId,item.assigneeName)
  for (const item of copies ?? []) if (item.recipientId && item.recipientName) names.set(item.recipientId,item.recipientName)
  for (const item of records ?? []) if (item.operatorId && item.operatorName) names.set(item.operatorId,item.operatorName)
  return names
})
const ongoing = computed(() => props.detail.tasks?.filter(task => task.status === 'PENDING') ?? [])
function marker(action?: string | null) {
  switch (action) {
    case 'START': case 'RESUBMIT': case 'SUB_START':
      return { tone: 'start', icon: Promotion }
    case 'APPROVE': case 'APPROVED': case 'SUB_END':
      return { tone: 'approved', icon: Check }
    case 'AUTO_PASS': case 'AUTO_APPROVE': case 'AUTO_SKIP':
      return { tone: 'auto', icon: Lightning }
    case 'RETURN': case 'WITHDRAW': case 'WITHDRAWN':
      return { tone: 'stopped', icon: Back }
    case 'REJECT': case 'REJECTED': case 'TERMINATE': case 'TERMINATED': case 'SUB_REJECT': case 'AUTO_REJECT':
      return { tone: 'stopped', icon: Close }
    case 'BRANCH': case 'JUMP':
      return { tone: 'routed', icon: Connection }
    case 'ADD_BEFORE': case 'ADD_AFTER': case 'REMOVE_SIGN':
      return { tone: 'routed', icon: UserFilled }
    case 'CC': case 'CC_READ': case 'COMMENT': case 'REMIND':
      return { tone: 'routed', icon: Message }
    default:
      return { tone: 'routed', icon: Right }
  }
}
const history = computed(() => {
  const items = (props.detail.records ?? []).map(record => ({
    record, at: Date.parse(record.createdAt ?? ''), ...marker(record.action),
  }))
  // 合并抄送等记录后仍按发生时间正序，同一时刻保留接口顺序。时间缺失时不推测先后。
  if (items.every(item => Number.isFinite(item.at))) items.sort((a, b) => a.at - b.at)
  return items
})
</script>
<template>
  <section class="oa-progress">
    <el-tabs v-model="tab">
      <el-tab-pane name="track" :label="t('oa.track')">
        <el-timeline v-if="history.length">
          <el-timeline-item v-for="{ record, tone, icon } in history" :key="record.id" :class="tone" :icon="icon" hide-timestamp>
            <div class="record-head">
              <strong>{{ actionLabel(record.action) }}</strong>
              <time :datetime="record.createdAt">{{ dateTime(record.createdAt) }}</time>
            </div>
            <div v-if="record.nodeKey && names.has(record.nodeKey)" class="record-node">{{ names.get(record.nodeKey) }}</div>
            <div class="participant">
              {{ record.operatorName }}
              <span v-if="record.targetNodeKey && names.has(record.targetNodeKey)"> → {{ names.get(record.targetNodeKey) }}</span>
              <span v-if="record.targetUserName || record.targetUserId"> → {{ record.targetUserName?.trim() || users.get(record.targetUserId!) || '—' }}</span>
            </div>
            <p v-if="record.comment">{{ record.comment }}</p>
            <RecordEvidence v-if="detail.instance?.id && (record.attachmentIds?.length || record.signatureFileId)"
              :record="record" :instance-id="detail.instance.id" :monitor="monitor" />
          </el-timeline-item>
        </el-timeline>
        <p v-else>{{ t('common.noRecords') }}</p>
        <div v-if="ongoing.length" class="ongoing">
          <strong>{{ t('oa.current') }}</strong>
          <div v-for="task in ongoing" :key="task.id">
            <span>{{ task.nodeName }} · {{ task.assigneeName }}</span> <StateTag :state="task.status" />
            <StateTag v-if="task.claimState" :state="task.claimState" group="claim" />
            <small v-if="task.dueAt">{{ t('oa.dueAt') }} · {{ dateTime(task.dueAt) }}</small>
          </div>
        </div>
        <div v-if="detail.children?.length" class="ongoing">
          <strong>{{ t('oa.node.SUB_PROCESS') }}</strong>
          <div v-for="child in detail.children" :key="child.instanceId">
            {{ names.get(child.nodeKey!) || t('oa.node.SUB_PROCESS') }} <StateTag :state="child.status" />
          </div>
        </div>
      </el-tab-pane>
      <el-tab-pane name="graph" :label="t('oa.graph')" lazy>
        <FlowCanvas v-if="tab==='graph'" :graph="graph" class="diagram" />
      </el-tab-pane>
      <el-tab-pane v-if="detail.instance?.id" name="comments" :label="t('oa.comments')" lazy>
        <Comments :detail="detail" :monitor="monitor" @draft="(dirty,busy)=>emit('draft',dirty,busy)" />
      </el-tab-pane>
    </el-tabs>
  </section>
</template>
<style scoped>
.oa-progress {
  min-width:0;
  overflow-wrap:anywhere;
  border:1px solid var(--border);
  border-radius:10px;
  overflow:clip;
  background:var(--panel);
}
.oa-progress :deep(.el-tabs__header) {
  --el-tabs-header-height:43px;
  padding-inline:14px;
  background:var(--sub);
  margin:0;
  border-bottom:1px solid var(--border);
}
.oa-progress :deep(.el-tabs__nav-wrap::after) { display:none }
.oa-progress :deep(.el-tabs__item) { padding-inline:10px; font-size:13px }
.oa-progress :deep(.el-tabs__content) { padding:14px }
.oa-progress .diagram { height:clamp(355px,50dvh,570px) }
.oa-progress :deep(.el-timeline) { padding:0; margin:0 }
.oa-progress :deep(.el-timeline-item) { padding-bottom:16px }
.oa-progress :deep(.el-timeline-item:last-child) { padding-bottom:0 }
.oa-progress :deep(.el-timeline-item__wrapper) { padding-inline-start:32px; top:0 }
.oa-progress :deep(.el-timeline-item__tail) { left:10px; border-color:var(--border); border-width:1px }
.oa-progress :deep(.el-timeline-item__node) {
  left:0;
  width:22px;
  height:22px;
  border:1px solid color-mix(in srgb,var(--tone) 35%,var(--panel));
  background:color-mix(in srgb,var(--tone) 9%,var(--panel));
}
.oa-progress :deep(.el-timeline-item__icon) { color:var(--tone); font-size:13px }
.start { --tone:var(--accent) }
.approved { --tone:var(--good) }
.auto { --tone:#2563cc }
.routed { --tone:#526986 }
.stopped { --tone:var(--bad) }
[data-mode="dark"] .auto { --tone:#80b6ff }
[data-mode="dark"] .routed { --tone:#a1b4cf }
.record-head { display:flex; flex-wrap:wrap; align-items:center; gap:2px 8px; line-height:22px }
.record-head strong { font-weight:600; color:var(--tone) }
.record-head time { margin-inline-start:auto; color:var(--quiet); font-size:12px; font-variant-numeric:tabular-nums }
.record-node, .participant, .oa-progress p { font-size:13px; line-height:1.55; margin:2px 0 0 }
.record-node { color:var(--text) }
.participant { color:var(--muted) }
.oa-progress p { white-space:pre-wrap; color:var(--ink) }
.ongoing { margin-top:14px; padding-top:10px; border-top:1px dashed var(--border); line-height:1.7; font-size:13px }
.ongoing strong { color:var(--accent) }
.ongoing > div { display:flex; align-items:center; gap:6px; flex-wrap:wrap; margin-top:4px }
@media(max-width:540px) {
  .oa-progress :deep(.el-tabs__content) { padding:12px }
  .oa-progress :deep(.el-tabs__item) { padding-inline:7px }
}
</style>
