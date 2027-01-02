<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Button as TButton, Checkbox as TCheckbox, Tag as TTag } from 'tdesign-vue-next'
import { computed, defineAsyncComponent, inject, ref, shallowRef, watch } from 'vue'
import { routeLocationKey, routerKey } from 'vue-router'
import { createReusableTemplate } from '@vueuse/core'
import { ChartAnalyticsIcon as DataAnalysis, TaskCheckedIcon as DocumentChecked } from 'tdesign-icons-vue-next'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import PagedRecords from '../../../components/PagedRecords.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import SysDict from '../../../components/SysDict.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { pageStateKey } from '../../../hooks/workspaceState'
import { dateTime } from '../../../utils/displayFormatters'
import { request, type Row } from '../../../utils/apiClient'
import type { OaInstanceDetail, OaTaskItem } from '../../../types/v1.generated'
import { booleanOptions, isChineseLocale, t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { useActivity } from '../../collaboration/composables/useActivity'
import OfflineIcon from '../../../components/icons/OfflineIcon.vue'
import type { Reference } from '../model/actions'
import { validId } from '../model/formModel'
import DelegateList from '../components/DelegateList.vue'
import StateTag from '../components/StateTag.vue'
import ApprovalDetail from '../components/ApprovalDetail.vue'
import StartDialog from '../components/StartDialog.vue'
import BatchApproval from '../components/BatchApproval.vue'

const props = defineProps<{ section: 'tasks' | 'instances' }>()
const Statistics = defineAsyncComponent(()=>import('../components/Statistics.vue'))
const stats = ref(false)
const [DefineSections, Sections] = createReusableTemplate()
const session = useSessionStore()
const activity = useActivity()
const { busy, perform } = useRecordAction()
const route = inject(routeLocationKey, null)
const router = inject(routerKey, null)
const workspace = inject(pageStateKey, null)
const query = route?.query ?? {}
const tabs = computed(() => {
  const items = props.section === 'tasks'
    ? [
      ['pending','oa.pending','ri:inbox-line','oa.task.view'],
      ['done','oa.done','ri:checkbox-circle-line','oa.task.view'],
      ['all','oa.allTasks','ri:list-check-2','oa.task.view'],
      ['cc','oa.copies','ri:mail-send-line','oa.cc.view'],
      ['delegates','oa.delegates','ri:user-shared-line','oa.delegate.manage'],
    ] : [
      ['mine','menu.oa.instances','ri:file-list-3-line','oa.instance.view'],
      ['cc','oa.copies','ri:mail-send-line','oa.cc.view'],
      ['monitor','menu.oa.monitor','ri:dashboard-line','oa.monitor'],
    ]
  return items.filter(item => session.allowed(item[3]))
})
const tab = ref(props.section === 'tasks' && validId(query.ccId) ? 'cc' : '')
const active = computed(() => tabs.value.find(item => item[0] === tab.value)?.[0] ?? tabs.value[0]?.[0])
const copies = computed(() => active.value === 'cc')
const tasks = computed(() => ['pending','done','all'].includes(active.value))
const path = computed(() => copies.value ? '/oa/tasks/cc' : tasks.value ? '/oa/tasks' : '/oa/instances')
const fixed = computed(() => {
  if (active.value === 'monitor') return { scope:'ALL' }
  if (active.value === 'pending' || active.value === 'done') return { state:active.value.toUpperCase() }
  return {}
})
const labels = computed<Record<string,string>>(() => {
  const result: Record<string,string> = { title:'oa.title', serialNo:'oa.serialNo', processName:'oa.workflow' }
  if (tasks.value) Object.assign(result, { nodeName:'oa.step', kind:'common.category', taskState:'oa.taskStatus', dueAt:'oa.dueAt', timeoutAt:'oa.timeoutAt' })
  if (active.value !== 'mine') result.initiatorName = 'oa.initiator'
  if (!tasks.value && !copies.value) result.category = 'oa.category'
  result.status = 'oa.status'
  if (copies.value) result.readAt = 'oa.readState'
  result.createdAt = tasks.value || copies.value ? 'oa.activatedAt' : 'common.createdAt'
  if (active.value === 'done') result.finishedAt = 'oa.finishedAt'
  return result
})
// 已办页多一个办结时间。实宽合计含操作列仍低于 1600px，列名和时间不被固定列压住。
const taskWidths = {
  title:192, serialNo:224, processName:104, nodeName:96, kind:68, taskState:isChineseLocale() ? 100 : 156,
  dueAt:136, timeoutAt:136, initiatorName:84, status:isChineseLocale() ? 100 : 148, createdAt:140, finishedAt:140,
}
const list = ref<InstanceType<typeof PagedRecords>>()
const batch = computed(()=>active.value==='pending' && session.allowed('oa.task.approve'))
const eligible = computed(()=>batch.value ? (list.value?.rows as OaTaskItem[] ?? []).filter(({task,instance})=>
  validId(task?.id) && task?.version!=null && task.assigneeId===session.current?.userId && task.status==='PENDING' &&
  !['OPEN','RESERVED'].includes(task.claimState ?? '') && instance?.status==='RUNNING') : [])
const picked = ref<string[]>([])
const review = shallowRef<OaTaskItem[]>()
watch([active,()=>list.value?.rows],()=>{picked.value=[]})
function check(id:string,value:boolean) {
  if (value && picked.value.length<100 && !picked.value.includes(id)) picked.value.push(id)
  if (!value) picked.value=picked.value.filter(item=>item!==id)
}
const selected = ref<Reference>()
const previous = shallowRef<OaInstanceDetail>()
const instance = (row: Row) => row.instance ?? row
function link() {
  if (props.section === 'tasks') {
    if (validId(query.taskId) && session.allowed('oa.task.view')) selected.value = { context:'task', id:query.taskId }
    else if (validId(query.ccId) && session.allowed('oa.cc.view')) selected.value = { context:'cc', id:query.ccId }
  } else if (validId(query.detail) && session.allowed('oa.instance.view')) selected.value = { context:'mine', id:query.detail }
  // 直达参数只消费一次。原位更新页签快照，避免普通导航恢复旧单。
  const key = props.section === 'tasks' ? 'taskId' : 'detail'
  if (!route || query[key] === undefined) return
  const consumed = { [key]: undefined }
  if (workspace?.replaceQuery) void workspace.replaceQuery(consumed)
  else void router?.replace({ path:route.path, query:{ ...query, ...consumed }, hash:route.hash })
}
link()
function view(row: Row) {
  const id = row.task?.id ?? row.cc?.id ?? row.id
  if (validId(id)) selected.value = { id, context: copies.value ? 'cc' : tasks.value ? 'task' : active.value === 'monitor' ? 'monitor' : 'mine' }
}
function reload() {
  picked.value=[]
  activity.changed()
  void list.value?.load()
}
function read(id:string) {
  return perform(async () => {
    await request('/oa/tasks/cc/' + id + '/read', { method:'PUT' })
    reload()
  })
}
</script>
<template>
  <DefineSections>
    <nav class="page-section-tabs section-switcher" role="tablist" :aria-label="t('menu.oa.' + section)">
      <t-button :theme="active === key ? 'primary' : 'default'" variant="text" v-for="[key,label,icon] in tabs" :key="key" role="tab" :aria-selected="active === key" @click="tab=key">
        <template #icon><OfflineIcon :name="icon" /></template>{{ t(label) }}
      </t-button>
    </nav>
  </DefineSections>
  <DelegateList v-if="active === 'delegates'"><template #tabs><Sections /></template></DelegateList>
  <PagedRecords v-else-if="active" :key="active" ref="list" :path="path" :title="'menu.oa.' + section" :column-key="path + ':' + active"
    :row-key="tasks ? 'task.id' : copies ? 'cc.id' : 'id'" :fixed-filters="fixed" :hide-keyword="copies" :labels="labels"
    :actions-width="copies ? 105 : 80" :wrap-columns="tasks ? Object.keys(taskWidths) : ['title','serialNo']"
    :widths="tasks ? taskWidths : {title:196,serialNo:224,processName:128,status:140,readAt:116}">
    <template #tabs><Sections /></template>
    <template v-if="active==='monitor' || batch" #toolbar-actions="{loading}">
      <t-button theme="default" variant="outline" v-if="active==='monitor'" @click="stats=true"><template #icon><DataAnalysis /></template>{{ t('oa.statistics') }}</t-button>
      <t-button theme="primary" v-if="batch" :disabled="loading || !picked.length"
        @click="review=eligible.filter(item=>picked.includes(item.task!.id!))"><template #icon><DocumentChecked /></template>{{ t('oa.batchApprove') }} ({{ picked.length }})</t-button>
    </template>
    <template #filters="{ filters }">
      <t-checkbox v-if="batch" :disabled="!eligible.length" :checked="!!eligible.length && picked.length===Math.min(100,eligible.length)"
        :indeterminate="!!picked.length && picked.length<Math.min(100,eligible.length)"
        @change="picked=$event ? eligible.slice(0,100).map(item=>item.task!.id!) : []">{{ t('oa.pickPage') }}</t-checkbox>
      <small v-if="active === 'monitor'" class="muted">{{ t('oa.monitorHint') }}</small>
      <AdaptiveSelect v-if="copies" v-model="filters.unread" :options="booleanOptions(session.dicts.oa_cc_unread)"
        clearable :aria-label="t('oa.readState')" :placeholder="t('oa.readState')" />
      <SysDict v-else-if="!fixed.state" v-model="filters.state" mode="select" :code="tasks ? 'oa_task_state' : 'oa_instance_state'"
        clearable :placeholder="t('common.status')" :aria-label="t('common.status')" />
    </template>
    <template #title="{row,loading}">
      <div class="flex min-w-0 items-center gap-2 wrap-anywhere">
        <t-checkbox v-if="batch" class="shrink-0" :aria-label="row.instance?.title" :checked="picked.includes(row.task.id)"
          :disabled="loading || !eligible.some(item=>item.task?.id===row.task.id) || picked.length>=100 && !picked.includes(row.task.id)"
          @change="check(row.task.id,!!$event)" />
        <span class="min-w-0 whitespace-normal wrap-anywhere text-pretty">{{ instance(row).title || '—' }}</span>
      </div>
    </template>
    <template #serialNo="{row}"><span class="whitespace-normal wrap-anywhere">{{ readableOaName(instance(row).id,instance(row).serialNo) || '—' }}</span></template>
    <template #processName="{row}">{{ readableOaName(instance(row).definitionId,instance(row).processName) || '—' }}</template>
    <template #category="{row}"><SysDict code="oa_process_category" :model-value="row.category" /></template>
    <template #initiatorName="{row}">{{ readableOaName(instance(row).initiatorId,instance(row).initiatorName) || '—' }}</template>
    <template #status="{row}"><StateTag :state="instance(row).status" /></template>
    <template #taskState="{row}">
      <div class="tag-line">
        <StateTag :state="row.task.status" />
        <StateTag v-if="row.task.claimState && row.task.claimState!==row.task.status" group="claim" :state="row.task.claimState" />
      </div>
    </template>
    <template #dueAt="{row}">{{ dateTime(row.task.dueAt) }}</template>
    <template #timeoutAt="{row}">{{ dateTime(row.task.timeoutAt) }}</template>
    <template #nodeName="{row}">{{ readableOaName(row.task.nodeKey,row.task.nodeName) || '—' }}</template>
    <template #kind="{row}">{{ t('oa.kind.' + row.task.kind, {}, '—') }}</template>
    <template #readAt="{row}"><t-tag variant="light-outline" :theme="row.cc.readAt ? 'default' : 'primary'">{{ t(row.cc.readAt ? 'oa.read' : 'oa.unread') }}</t-tag></template>
    <template #createdAt="{row}">{{ dateTime(row.task?.activatedAt ?? row.cc?.createdAt ?? row.createdAt) }}</template>
    <template #finishedAt="{row}">{{ dateTime(row.task.finishedAt) }}</template>
    <template #actions="{ row }">
      <TableActionIcon v-if="row.task?.status === 'PENDING'" action="edit" :label="t('oa.handle')" @click="view(row)" />
      <TableActionIcon v-else action="detail" :label="t('oa.detail')" @click="view(row)" />
      <TableActionIcon v-if="row.cc && !row.cc.readAt" action="read" :label="t('oa.markRead')" :disabled="busy" @click="read(row.cc.id)" />
    </template>
  </PagedRecords>
  <BatchApproval v-if="review" :items="review" @changed="reload" @close="review=undefined" />
  <Statistics v-if="active==='monitor' && stats" @close="stats=false" />
  <ApprovalDetail v-if="selected" :reference="selected" @close="selected=undefined" @changed="reload"
    @again="previous=$event; selected=undefined" />
  <StartDialog v-if="previous?.instance?.definitionId" :definition-id="previous.instance.definitionId" :previous="previous"
    @close="previous=undefined" @saved="previous=undefined; list?.load(1)" />
</template>
