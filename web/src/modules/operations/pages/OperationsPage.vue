<script setup lang="ts">
import { settingSource, useOverrides } from '../../configuration/composables/useOverrides'
import { Button as TButton, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import LogTimeFilter from '../components/LogTimeFilter.vue'
import { clientLabels, logLabel, maskedSessionIp, readable, sessionClientLabels, sessionClientWidths, taskLabel } from '../model/logPresentation'
import ClientValue from '../components/ClientValue.vue'
import ClientDetails from '../components/ClientDetails.vue'
import { PoweroffIcon as SwitchButton } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { inject, computed, onDeactivated, ref, shallowRef } from 'vue'
import { routeLocationKey } from 'vue-router'
import ScheduleEditor from '../components/ScheduleEditor.vue'
import ArchiveControls from '../components/ArchiveControls.vue'
import { canRun } from '../model/taskSchedule'
import DirectoryFilter from '../components/DirectoryFilter.vue'
import type { OnlineUser, TaskStatusInput } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import TaskMessage from '../components/TaskMessage.vue'
import TaskResult from '../components/TaskResult.vue'
import PagedRecords from '../../../components/PagedRecords.vue'
import { request, type Row } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import TaskExecutionHistory from '../components/TaskExecutionHistory.vue'

const props = defineProps<{ online?: boolean }>()
const path = props.online ? '/ops/online-users' : '/ops/tasks'
const labels: Record<string,string> = props.online ?
  { account:'audit.userEntity', tenantName:'space.tenant', ...sessionClientLabels, loginAt:'operations.onlineUsers.issuedAt', expiresAt:'space.expireTime' } :
  { name:'common.name', code:'common.code', cronExpression:'operations.schedule.cron', status:'common.status',
    lastRunAt:'operations.lastRun', lastStatus:'monitor.lastStatus', lastDurationMs:'monitor.duration', lastMessage:'monitor.message' }
const session = useSessionStore()
const manage = computed(() => session.allowed('ops.manage'))
const statusKeys: Record<number,string> = {1:'wave.auto',2:'wave.paused',3:'wave.disabled'}
if (!props.online) Object.assign(labels, { nextRunAt:'wave.next', instanceLocal:'wave.scope', remark:'platform.remark' })
const editor = shallowRef<Row>()
const detail = shallowRef<OnlineUser>()
const query = inject(routeLocationKey, null)?.query
const history = shallowRef<Row>()
const activeTask = computed(() => list.value?.rows?.find(row => row.id === history.value?.id) ?? history.value)
if (!props.online && typeof query?.taskId === 'string' && /^\d+$/.test(query.taskId)) {
  history.value = { id:query.taskId, name:typeof query.taskName === 'string' ? query.taskName : undefined, nodeId:typeof query.nodeId === 'string' ? query.nodeId : undefined }
}
onDeactivated(() => { history.value = undefined; detail.value = undefined })
async function refresh() {
  editor.value = undefined
  await list.value?.load()
}
function onlineDetail(sid:string) {
  void perform(async () => { detail.value = await request<OnlineUser>(path + '/' + encodeURIComponent(sid)) })
}
const list = ref<InstanceType<typeof PagedRecords>>()
const { busy, perform } = useRecordAction()
const { canReset, restore } = useOverrides(busy)
async function act(row: Row, kind:'kick'|'trigger'|'status', status?:number) {
  if (!manage.value || (kind === 'trigger' && !canRun(row)) || (kind === 'kick' && row.isCurrent)) return
  const epoch = session.epoch
  const prompt = kind === 'kick' ? t('operations.onlineUsers.confirm', { name:row.account, time:dateTime(row.loginAt) })
    : kind === 'trigger' ? t('operations.schedule.confirm', { task:row.name })
      : t('operations.schedule.toggle', { name:row.name, action:t(status === 2 ? 'wave.pause' : status === 3 ? 'common.disable' : 'common.enable') })
  await perform(async () => {
    if (session.epoch !== epoch) return
    const url = path + '/' + encodeURIComponent(props.online ? row.sid : row.id) + '/' + kind
    const result = await request(url, kind === 'status' ?
      { method:'PUT', body:{ status, version:row.version } satisfies TaskStatusInput } : { method:'POST' })
    if (kind === 'kick') { detail.value = undefined; MessagePlugin.success(t('operations.onlineUsers.ended')) }
    if (kind === 'status') MessagePlugin.success(t('common.saved'))
    if (kind === 'trigger') MessagePlugin.info(logLabel(result.lastMessage || result.lastStatus))
    await list.value?.load()
  }, prompt)
}
</script>
<template>
  <PagedRecords ref="list" :title="online ? 'operations.onlineUsers.title' : 'monitor.tasks'" :path="path" :labels="labels"
    :default-hidden="online ? undefined : ['code']"
    :wrap-columns="online ? ['ip','account'] : ['name','lastDurationMs','instanceLocal']"
    :widths="online ? { ...sessionClientWidths, account:188 } : { name:196, code:166, status:148, lastDurationMs:116, lastMessage:210, instanceLocal:148 }"
    :row-key="online ? 'sid' : 'id'" :actions-width="manage ? (online ? 90 : 120) : 78">
    <template v-if="!online && manage" #header>
      <ArchiveControls @archived="list?.load()" />
    </template>
    <template v-if="online" #filters="{filters}">
      <DirectoryFilter kind="tenant" v-model="filters.tenantId" />
      <DirectoryFilter kind="user" v-model="filters.userId" />
      <LogTimeFilter v-for="key in ['from','to']" :key="key" v-model="filters[key]" :label="'monitor.' + key" />
    </template>
    <template #status="{row,loading}">
      <RowStatusSwitch v-if="manage && [1,2,3].includes(row.status)" :value="row.status === 1"
        :name="row.name" :writable="manage" :disabled="busy || loading" :toggle="next => act(row,'status',next ? 1 : 3)" />
      <t-tag variant="light-outline" v-if="!manage || row.status === 2 || !statusKeys[row.status]" :theme="row.status === 1 ? 'success' : row.status === 2 ? 'warning' : 'default'">
        {{ statusKeys[row.status] ? t(statusKeys[row.status]) : '—' }}
      </t-tag>
    </template>
    <template #name="{row}">{{ taskLabel(row.code,row.name) }}<small v-if="!session.isSystem" class="block muted">{{ settingSource(row) }}</small></template>
    <template #lastMessage="{row}"><TaskMessage :message="row.lastMessage" /></template>
    <template #lastStatus="{row}"><TaskResult :status="row.lastStatus" /></template>
    <template #instanceLocal="{row}">{{ t(row.instanceLocal ? 'wave.local' : 'wave.cluster') }}</template>
    <template #account="{ row }">
      <div class="tag-line"><span>{{ readable(row.account) }}</span>
        <t-tag variant="light-outline" theme="primary" v-if="row.isCurrent">{{ t('operations.onlineUsers.current') }}</t-tag>
      </div>
    </template>
    <template #tenantName="{ row }">{{ readable(row.tenantName) }}</template>
    <template #ip="{ row }"><span dir="ltr" class="wrap-anywhere">{{ maskedSessionIp(row.ip) || '—' }}</span></template>
    <template v-for="(_, field) in clientLabels" :key="field" #[field]="{ row }"><ClientValue :client="row" :field="field" /></template>
    <template #actions="{ row }">
      <TableActionIcon action="detail" :label="t('common.detail')" v-if="online" :disabled="busy" @click="onlineDetail(row.sid)" />
      <TableActionIcon action="end" :label="t('operations.onlineUsers.end')" v-if="online && manage" :disabled="busy || row.isCurrent" @click="act(row,'kick')" />
      <TableActionIcon v-if="!online && !session.isSystem" action="restore" :label="t('workspace.reset')"
        :disabled="!canReset('ops/tasks', row)" @click="restore('ops/tasks',row,refresh)" />
      <TableActionIcon action="history" :label="t('operations.history.title')" v-if="!online" @click="history = row" />
      <template v-if="!online && manage">
        <TableActionIcon action="schedule" :label="t('operations.schedule.edit')" :disabled="busy" @click="editor = row" />
        <TableActionIcon action="run" :label="t('operations.schedule.run')" :disabled="busy || !canRun(row)" :hint="!canRun(row) ? t('operations.schedule.notRunnable') : undefined" @click="act(row,'trigger')" />
        <TableActionIcon v-if="row.status === 1" action="pause" :label="t('wave.pause')" :disabled="busy" @click="act(row,'status',2)" />
        <TableActionIcon action="disable" :label="t('common.disable')" v-if="row.status === 2" :disabled="busy" @click="act(row,'status',3)" />
      </template>
    </template>
  </PagedRecords>
  <ScheduleEditor v-if="editor" :task="editor" @close="editor = undefined" @saved="refresh" />
  <PageDialog v-if="detail" :model-value="true" :title="t('wave.session')" align-center width="min(680px,94vw)" @close="detail = undefined">
    <div class="grid min-w-0 grid-cols-1 gap-2 wrap-anywhere">
      <b>{{ readable(detail.account) }}</b>
      <p>{{ t('space.tenant') }} · {{ readable(detail.tenantName) }}</p>
      <ClientDetails :client="detail" online />
      <p>{{ t('operations.onlineUsers.issuedAt') }} · {{ dateTime(detail.loginAt) }}</p>
      <p>{{ t('space.expireTime') }} · {{ dateTime(detail.expiresAt) }}</p>
    </div>
    <template v-if="manage" #footer>
      <t-button theme="danger" :disabled="busy || detail.isCurrent" @click="act(detail,'kick')"><template #icon><SwitchButton /></template>{{ t('operations.onlineUsers.end') }}</t-button>
    </template>
  </PageDialog>
  <TaskExecutionHistory v-if="history" :node-id="history.nodeId" :disabled="activeTask?.status === 3" @changed="refresh" :id="history.id" :name="activeTask?.name || ''" @close="history = undefined" />
</template>
