<script setup lang="ts">
import { computed, defineAsyncComponent, inject, ref, shallowRef, watch } from 'vue'
import { routeLocationKey, routerKey } from 'vue-router'
import { createReusableTemplate } from '@vueuse/core'
import { ElButton, ElCheckbox, ElOption, ElTag } from 'element-plus'
import { DataAnalysis, DocumentChecked } from '@element-plus/icons-vue'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import PagedRecords from '../../components/PagedRecords.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import SysDict from '../../components/SysDict.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import { pageStateKey } from '../../hooks/workspaceState'
import { dateTime } from '../../utils/displayFormatters'
import { request, type Row } from '../../utils/apiClient'
import type { OaInstanceDetail, OaTaskItem } from '../../types/v1.generated'
import { t } from '../localization/messages'
import { useSessionStore } from '../identity/stores/sessionStore'
import { useActivity } from '../collaboration/activity'
import OfflineIcon from '../menu/OfflineIcon.vue'
import { instanceStates, type Reference } from './actions'
import { validId } from './formModel'
import DelegateList from './DelegateList.vue'
import StateTag from './StateTag.vue'
import ApprovalDetail from './ApprovalDetail.vue'
import StartDialog from './StartDialog.vue'
import BatchApproval from './BatchApproval.vue'

const props = defineProps<{ section: 'tasks' | 'instances' }>()
const Statistics = defineAsyncComponent(()=>import('./Statistics.vue'))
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
const states = computed(() => tasks.value
  ? ['PENDING','RESERVED','APPROVED','REJECTED','RETURNED','BLOCKED','AFTER','REMOVED','CANCELLED'] : instanceStates)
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
    <nav class="page-section-tabs section-switcher" :aria-label="t('menu.oa.' + section)">
      <el-button v-for="[key,label,icon] in tabs" :key="key" text :bg="active === key"
        :type="active === key ? 'primary' : undefined" :aria-pressed="active === key" @click="tab=key">
        <template #icon><OfflineIcon :name="icon" /></template>{{ t(label) }}
      </el-button>
    </nav>
  </DefineSections>
  <DelegateList v-if="active === 'delegates'"><template #tabs><Sections /></template></DelegateList>
  <PagedRecords v-else-if="active" :key="active" ref="list" :path="path" :title="'menu.oa.' + section" :column-key="path + ':' + active"
    :row-key="tasks ? 'task.id' : copies ? 'cc.id' : 'id'" :fixed-filters="fixed" :hide-keyword="copies" :labels="labels"
    :actions-width="copies ? 105 : 82" :widths="{title:180,serialNo:164,processName:128,nodeName:120,taskState:126,status:110}">
    <template #tabs><Sections /></template>
    <template v-if="active==='monitor' || batch" #toolbar-actions="{loading}">
      <el-button v-if="active==='monitor'" :icon="DataAnalysis" @click="stats=true">{{ t('oa.statistics') }}</el-button>
      <el-button v-if="batch" :icon="DocumentChecked" :disabled="loading || !picked.length" type="primary"
        @click="review=eligible.filter(item=>picked.includes(item.task!.id!))">{{ t('oa.batchApprove') }} ({{ picked.length }})</el-button>
    </template>
    <template #filters="{ filters }">
      <el-checkbox v-if="batch" :disabled="!eligible.length" :model-value="!!eligible.length && picked.length===Math.min(100,eligible.length)"
        :indeterminate="!!picked.length && picked.length<Math.min(100,eligible.length)"
        @change="picked=$event ? eligible.slice(0,100).map(item=>item.task!.id!) : []">{{ t('oa.pickPage') }}</el-checkbox>
      <small v-if="active === 'monitor'" class="muted">{{ t('oa.monitorHint') }}</small>
      <AdaptiveSelect v-if="copies" v-model="filters.unread" clearable :aria-label="t('oa.readState')" :placeholder="t('oa.readState')">
        <el-option :value="true" :label="t('oa.unread')" /><el-option :value="false" :label="t('oa.read')" />
      </AdaptiveSelect>
      <AdaptiveSelect v-else-if="!fixed.state" v-model="filters.state" clearable :placeholder="t('common.status')" :aria-label="t('common.status')">
        <el-option v-for="state in states" :key="state" :value="state" :label="t('oa.state.'+state)" />
      </AdaptiveSelect>
    </template>
    <template #title="{row,loading}">
      <div class="oa-title">
        <el-checkbox v-if="batch" :aria-label="row.instance?.title" :model-value="picked.includes(row.task.id)"
          :disabled="loading || !eligible.some(item=>item.task?.id===row.task.id) || picked.length>=100 && !picked.includes(row.task.id)"
          @change="check(row.task.id,!!$event)" />
        <span>{{ instance(row).title || '—' }}</span>
      </div>
    </template>
    <template #serialNo="{row}">{{ instance(row).serialNo || '—' }}</template>
    <template #processName="{row}">{{ instance(row).processName || '—' }}</template>
    <template #category="{row}"><SysDict code="oa_process_category" :model-value="row.category" /></template>
    <template #initiatorName="{row}">{{ instance(row).initiatorName || '—' }}</template>
    <template #status="{row}"><StateTag :state="instance(row).status" /></template>
    <template #taskState="{row}">
      <StateTag :state="row.task.status" />
      <StateTag v-if="row.task.claimState && row.task.claimState!==row.task.status" group="claim" :state="row.task.claimState" />
    </template>
    <template #dueAt="{row}">{{ dateTime(row.task.dueAt) }}</template>
    <template #timeoutAt="{row}">{{ dateTime(row.task.timeoutAt) }}</template>
    <template #nodeName="{row}">{{ row.task.nodeName }}</template>
    <template #kind="{row}">{{ t('oa.kind.' + row.task.kind, {}, '—') }}</template>
    <template #readAt="{row}"><el-tag :type="row.cc.readAt ? 'info' : 'primary'">{{ t(row.cc.readAt ? 'oa.read' : 'oa.unread') }}</el-tag></template>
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
<style scoped>
.oa-title { display:flex; gap:8px; align-items:center; min-width:0; overflow-wrap:anywhere }
.oa-title .el-checkbox { margin:0; flex-shrink:0 }
</style>
