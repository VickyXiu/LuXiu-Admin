<script setup lang="ts">
import TableEmpty from '../../../components/TableEmpty.vue'
import { readableOaName } from '../composables/useOaOptions'
import { TabPanel as TTabPanel, Tabs as TTabs, Timeline as TTimeline, TimelineItem as TTimelineItem } from 'tdesign-vue-next'
import { computed, defineAsyncComponent, ref } from 'vue'
import { ArrowLeftIcon as Back, CheckIcon as Check, CloseIcon as Close, TreeRoundDotIcon as Connection, ThunderIcon as Lightning, MailIcon as Message, SendIcon as Promotion, ArrowRightIcon as Right, UserFilledIcon as UserFilled } from 'tdesign-icons-vue-next'
import type { OaInstanceDetail } from '../../../types/v1.generated'
import { dateTime } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
import { actionLabel } from '../../operations/model/logPresentation'
import StateTag from './StateTag.vue'
import Comments from './Comments.vue'
import RecordEvidence from './RecordEvidence.vue'
import type { Diagram } from '../model/graph'

const FlowCanvas = defineAsyncComponent(() => import('./FlowCanvas.vue'))
const props = defineProps<{ detail: OaInstanceDetail; monitor?:boolean }>()
const emit = defineEmits<{draft:[dirty:boolean,busy:boolean]}>()
const tab = ref('track')
const graph = computed<Diagram>(() => {
  const projection = props.detail.flowGraph
  return {
    nodes:(projection?.nodes ?? []).flatMap(node => node.key && node.type && node.name ?
      [{key:node.key,type:node.type,name:readableOaName(node.key,node.name) ?? '—',status:node.status}] : []),
    edges:(projection?.edges ?? []).flatMap(edge => edge.sourceNodeId && edge.targetNodeId ?
      [{sourceNodeId:edge.sourceNodeId,targetNodeId:edge.targetNodeId}] : []),
  }
})
const names = computed(() => new Map(graph.value.nodes.map(node=>[node.key,node.name])))
const users = computed(() => {
  const names = new Map<string,string>()
  function add(id?:string|null, label?:string|null) {
    const name = readableOaName(id,label)
    if (id && name) names.set(id,name)
  }
  const {instance,records,tasks,copies} = props.detail
  add(instance?.initiatorId,instance?.initiatorName)
  for (const item of tasks ?? []) add(item.assigneeId,item.assigneeName)
  for (const item of copies ?? []) add(item.recipientId,item.recipientName)
  for (const item of records ?? []) add(item.operatorId,item.operatorName)
  return names
})
const ongoing = computed(() => props.detail.tasks?.filter(task => task.status === 'PENDING') ?? [])
function recordAction(action?: string | null) {
  const label = actionLabel(action)
  return label === action?.trim() ? '—' : label
}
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
  <section class="oa-progress min-w-0 overflow-clip rounded-lg wrap-anywhere">
    <t-tabs v-model="tab">
      <t-tab-panel value="track" :label="t('oa.track')">
        <t-timeline v-if="history.length">
          <t-timeline-item v-for="{ record, tone, icon } in history" :key="record.id" :class="tone"><template #dot><component :is="icon" /></template>
            <div class="record-head flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
              <strong>{{ recordAction(record.action) }}</strong>
              <time :datetime="record.createdAt">{{ dateTime(record.createdAt) }}</time>
            </div>
            <div v-if="record.nodeKey && names.has(record.nodeKey)" class="record-node">{{ names.get(record.nodeKey) }}</div>
            <div class="participant">
              {{ readableOaName(record.operatorId,record.operatorName) || users.get(record.operatorId!) || '—' }}
              <span v-if="record.targetNodeKey && names.has(record.targetNodeKey)"> → {{ names.get(record.targetNodeKey) }}</span>
              <span v-if="record.targetUserName || record.targetUserId"> → {{ readableOaName(record.targetUserId,record.targetUserName) || users.get(record.targetUserId!) || '—' }}</span>
            </div>
            <p v-if="record.comment">{{ record.comment }}</p>
            <RecordEvidence v-if="detail.instance?.id && (record.attachmentIds?.length || record.signatureFileId)"
              :record="record" :instance-id="detail.instance.id" :monitor="monitor" />
          </t-timeline-item>
        </t-timeline>
        <TableEmpty v-else />
        <div v-if="ongoing.length" class="ongoing">
          <strong>{{ t('oa.current') }}</strong>
          <div v-for="task in ongoing" :key="task.id">
            <span>{{ readableOaName(task.nodeKey,task.nodeName) || '—' }} · {{ readableOaName(task.assigneeId,task.assigneeName) || '—' }}</span> <StateTag :state="task.status" />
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
      </t-tab-panel>
      <t-tab-panel value="graph" :label="t('oa.graph')" :destroy-on-hide="false">
        <FlowCanvas v-if="tab==='graph'" :graph="graph" class="diagram" />
      </t-tab-panel>
      <t-tab-panel v-if="detail.instance?.id" value="comments" :label="t('oa.comments')" lazy :destroy-on-hide="false">
        <Comments :detail="detail" :monitor="monitor" @draft="(dirty,busy)=>emit('draft',dirty,busy)" />
      </t-tab-panel>
    </t-tabs>
  </section>
</template>
<style scoped>
.oa-progress {
  border:1px solid var(--border);
  background:var(--panel);
}
.oa-progress :deep(.t-tabs__header) {
  padding-inline:12px;
  background:var(--sub);
  margin:0;
  border-bottom:1px solid var(--border);
}
.oa-progress :deep(.t-tabs__nav-item) { font-size:var(--td-font-size-body-small) }
.oa-progress :deep(.t-tabs__content) { padding:12px 16px 16px }
.oa-progress .diagram { height:clamp(355px,50dvh,570px) }
.oa-progress :deep(.t-timeline-item) { min-height:0 }
.oa-progress :deep(.t-timeline-item__wrapper) { flex:0 0 24px }
.oa-progress :deep(.t-timeline-item__content) { min-width:0; padding:0 0 4px; padding-inline-start:8px }
.oa-progress :deep(.t-timeline-item__dot--custom) { top:0 }
.oa-progress :deep(.t-timeline-item__dot-content) {
  display:grid;
  place-items:center;
  width:24px;
  height:24px;
  border-radius:50%;
  border:1px solid color-mix(in srgb,var(--tone) 32%,var(--panel));
  background:color-mix(in srgb,var(--tone) 8%,var(--panel));
  color:var(--tone);
  font-size:16px;
}
.start { --tone:var(--accent) }
.approved { --tone:var(--good) }
.auto { --tone:var(--td-text-color-brand) }
.routed { --tone:var(--td-text-color-secondary) }
.stopped { --tone:var(--bad) }
.record-head { line-height:24px }
.record-head strong { font-weight:600; color:var(--tone) }
.record-head time { margin-inline-start:auto; color:var(--quiet); font-size:var(--td-font-size-body-small); font-variant-numeric:tabular-nums }
.record-node, .participant, .oa-progress p { font-size:var(--td-font-size-body-small); line-height:1.55; margin:4px 0 0 }
.record-node { color:var(--text) }
.participant { color:var(--muted) }
.oa-progress p { white-space:pre-wrap; color:var(--ink) }
.ongoing { margin-top:16px; padding-top:12px; border-top:1px dashed var(--border); line-height:1.7; font-size:var(--td-font-size-body-small) }
.ongoing strong { color:var(--accent) }
.ongoing > div { display:flex; align-items:center; gap:8px; flex-wrap:wrap; margin-top:4px }
@media(max-width:540px) {
  .oa-progress :deep(.t-tabs__content) { padding:12px }
}
</style>
