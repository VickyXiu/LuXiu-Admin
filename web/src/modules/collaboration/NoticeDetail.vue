<script setup lang="ts">
import { computed, ref, type Component } from 'vue'
import { ElButton, ElDatePicker, ElMessage, ElMessageBox } from 'element-plus'
import {
  Check, CircleClose, Close, Delete, EditPen, Promotion, Refresh, RefreshLeft,
  Stamp, Tickets, Timer,
} from '@element-plus/icons-vue'
import { usePageGuard } from '../../hooks/workspaceState'
import { PageDialog } from '../../components/PageOverlays'
import SysDict from '../../components/SysDict.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { ApiError, request } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import AuditActor from '../directory/AuditActor.vue'
import NoticeContent from '../notice/components/NoticeContent.vue'
import { useActivity, onPageVisit, useSnapshot } from './activity'
import { actionLabels, command, type Action, type Notice } from './model'
import NoticeFiles from './NoticeFiles.vue'
import NoticeTranslations from './NoticeTranslations.vue'
import type { PublishPreview } from '../../types/v1.generated'
import NoticeDraft from './NoticeDraft.vue'
import ReceiptSummary from './ReceiptSummary.vue'
import ReceiptList from './ReceiptList.vue'
import { useRequestError } from '../../hooks/useRequestError'

const showRequestError = useRequestError()

const session = useSessionStore()
const activity = useActivity()
const props = defineProps<{ id: string; perspective: 'manage' | 'mine' }>()
const emit = defineEmits<{ close: []; changed: [] }>()
const dialogTitle = computed(() => t(props.perspective === 'mine' ? 'notice.read.title' : 'notice.detail.title'))
const path = props.perspective === 'mine' ? '/notices/mine/' + props.id : '/notices/' + props.id + '/manage'
const { data: notice, error, loading, load } = useSnapshot<Notice>(path)
const review = ref<{ action:'schedule'|'publish'; impact:PublishPreview }>()
const editing = ref<Notice>()
const scheduling = ref(false)
const scheduled = ref<Date>()
const receipts = ref(false)
const busy = ref<Action>()
const translations = ref<InstanceType<typeof NoticeTranslations>>()
usePageGuard(() => false, () => !!busy.value)
const noticeIcons = {
  edit: EditPen, delete: Delete, approve: Stamp, publish: Promotion, schedule: Timer,
  cancelSchedule: CircleClose, withdraw: RefreshLeft, confirmReceipt: Check, viewReceipts: Tickets,
} satisfies Record<Action, Component>
const actions = computed(() => notice.value?.availableActions?.filter(action => Object.hasOwn(actionLabels, action)
  && (props.perspective === 'mine' ? action === 'confirmReceipt' : action !== 'confirmReceipt')) ?? [])
function close() {
  if (!busy.value && !editing.value && !review.value && !scheduling.value && !receipts.value && !translations.value?.active) emit('close')
}
async function refresh() {
  if (editing.value || busy.value || review.value || scheduling.value || translations.value?.active) return
  if (await load() && props.perspective === 'mine') {
    if (notice.value?.receiptMode === 'AUTO' && notice.value.confirmed) activity.changed()
    emit('changed')
  }
}
function saved() {
  editing.value = undefined
  emit('changed')
  void refresh()
}
onPageVisit(refresh)

async function act(action: Action, confirmed = false) {
  const row = notice.value
  if (!row || busy.value || translations.value?.active || !actions.value.includes(action)) return
  if (action === 'edit') { editing.value = row; return }
  if (action === 'viewReceipts') return receipts.value = true
  if (action === 'schedule' && !scheduling.value) {
    scheduled.value = undefined
    scheduling.value = true
    return
  }
  if (action === 'schedule' && !(scheduled.value && scheduled.value.getTime() > Date.now())) {
    review.value = undefined
    ElMessage.warning(t('notice.invalidSchedule'))
    return
  }
  busy.value = action
  let reload = false
  let deleted = false
  try {
    if (action === 'publish' || action === 'schedule') {
      const impact = confirmed ? review.value?.impact : await request<PublishPreview>('/notices/' + row.id + '/publish-preview')
      const source = impact?.notice
      if (!impact || source?.id !== row.id || source.version !== row.version || source.contentVersion !== row.contentVersion) {
        ElMessage.warning(t('error.NOTICE_CONTENT_CONFLICT'))
        review.value = undefined
        scheduling.value = false
        reload = true
        return
      }
      if (!confirmed) {
        review.value = { action, impact }
        return
      }
      if (review.value?.action !== action) return
      review.value = undefined
    } else if (action !== 'confirmReceipt') {
      await ElMessageBox.confirm(t('notice.confirmAction', { title: row.title, action: t(actionLabels[action]), impact: '' }),
        t('form.confirm'), { confirmButtonText: t('form.confirm'), cancelButtonText: t('common.cancel'), type: 'warning' })
    }
    const { path, method, body } = command(action, row, scheduled.value?.toISOString())
    await request(path, { method, body })
    activity.changed()
    scheduling.value = false
    ElMessage.success(t('common.done'))
    deleted = action === 'delete'
    reload = !deleted
  } catch (e) {
    showRequestError(e)
    if (e instanceof ApiError && e.status === 409) {
      activity.changed()
      scheduling.value = false
      reload = true
    }
  } finally {
    busy.value = undefined
    if (deleted) emit('close')
    else if (reload) {
      if (props.perspective === 'manage') emit('changed')
      await refresh()
    }
  }
}
</script>

<template>
  <PageDialog :model-value="true" append-to-body align-center width="min(780px,94vw)" class="notice-dialog"
    :title="dialogTitle" :before-close="close">
    <template #header="{ titleId, titleClass }">
      <span :id="titleId" :class="titleClass">{{ dialogTitle }}</span>
      <el-button :icon="Refresh" :loading="loading" :disabled="!!busy" @click="refresh">{{ t('common.refresh') }}</el-button>
    </template>
    <ListQueryError :error="error" retryable @retry="refresh" />
    <p v-if="loading">{{ t('common.loading') }}</p>
    <article v-if="notice && !loading && !error" class="notice-body">
      <header class="facts">
        <span class="status" :data-state="notice.status">{{ t('status.' + notice.status) }}</span>
        <SysDict code="notice_type" :model-value="notice.noticeType" />
        <SysDict code="notice_priority" :model-value="notice.priority" />
        <span>{{ t('notice.revision', { number: notice.contentVersion }) }}</span>
      </header>
      <h2>{{ notice.title }}</h2>
      <div class="facts">
        <AuditActor v-if="notice.createdByName || notice.createdByType" :name="notice.createdByName" :type="notice.createdByType" />
        <span v-if="notice.publishedAt">{{ t('notice.publishedAt', { time: dateTime(notice.publishedAt) }) }}</span>
        <span v-else-if="notice.scheduledAt">{{ t('notice.scheduled', { time: dateTime(notice.scheduledAt) }) }}</span>
        <span v-else>{{ t('audit.updatedAt') }} · {{ dateTime(notice.updatedAt) }}</span>
        <span v-if="notice.approvedAt">{{ t('status.APPROVED') }} · {{ notice.approvedByName }} · {{ dateTime(notice.approvedAt) }}</span>
      </div>
      <p v-if="notice.readCount != null && notice.unreadCount != null">{{ t('wave.readStats',{read:notice.readCount,unread:notice.unreadCount}) }}</p>
      <p v-if="props.perspective === 'mine'">{{ t(notice.read ? 'inbox.read' : 'inbox.unread') }} {{ notice.readAt ? dateTime(notice.readAt) : '' }}</p>
      <NoticeFiles v-if="notice.attachments?.length" :items="notice.attachments" :notice-id="notice.id" />
      <NoticeContent :content="notice.content" :format="notice.contentFormat" />
      <div class="facts">
        <SysDict code="notice_publish_mode" :model-value="notice.publishMode" />
        <span>{{ t('audience.' + notice.audienceType) }} {{ notice.audienceIds?.length || '' }}</span>
        <SysDict code="receipt_mode" :model-value="notice.receiptMode" />
        <span v-if="notice.confirmed">{{ t('notice.confirmed') }} · {{ dateTime(notice.confirmedAt) }}</span>
        <ReceiptSummary v-if="actions.includes('viewReceipts')" :counts="notice" />
      </div>
      <p v-if="notice.remark && session.allowed('notice.view')">{{ t('platform.remark') }} · {{ notice.remark }}</p>
      <footer class="actions">
        <NoticeTranslations ref="translations" :disabled="!!busy" v-if="actions.includes('edit') && session.allowed('notice.edit')" :id="notice.id" @saved="activity.changed(); saved()" />
        <el-button :icon="noticeIcons[action]" v-for="action in actions" :key="action" :loading="busy === action" :disabled="!!busy"
          :type="['withdraw','delete'].includes(action) ? 'danger' : ['approve','publish','confirmReceipt'].includes(action) ? 'primary' : 'default'"
          @click="act(action)">{{ t(actionLabels[action]) }}</el-button>
      </footer>
      <NoticeDraft v-if="editing" :notice="editing" @close="editing = undefined" @saved="saved" />
      <ReceiptList v-if="receipts" :id="notice.id" @close="receipts = false" />
    </article>
    <PageDialog v-if="review" :model-value="true" :title="t('wave.audienceCheck')" width="min(680px,94vw)" @close="review=undefined">
      <h3>{{ notice?.title }}</h3>
      <p>{{ t('audience.' + notice?.audienceType) }} · <strong>{{ t('notice.previewReach',{count:review.impact.recipientCount ?? '—'}) }}</strong></p>
      <p v-if="review.action === 'schedule'">{{ t('notice.scheduled',{time:scheduled?.toLocaleString()}) }}</p>
      <p>{{ t('wave.excluded',{count:review.impact.excludedCount ?? 0,disabled:review.impact.excluded?.DISABLED ?? 0,outside:review.impact.excluded?.OUTSIDE_AUDIENCE ?? 0}) }}</p>
      <div v-for="group in (['departments','roles'] as const)" :key="group">
        <h4>{{ t(group === 'roles' ? 'audience.ROLE' : 'audience.ORG') }}</h4>
        <div class="facts"><span v-for="part in review.impact[group]" :key="part.id">{{ part.name }} · {{ part.count }}</span>
          <span v-if="!review.impact[group]?.length">—</span></div>
      </div>
      <h4>{{ t('notice.recipients') }} <small v-if="review.impact.truncated">{{ t('wave.sample') }}</small></h4>
      <div class="facts"><span v-for="person in review.impact.recipients" :key="person.id">{{ person.realName }} · {{ person.orgName }}</span></div>
      <p class="muted">{{ t('wave.estimate') }}</p>
      <template #footer>
        <el-button :icon="Close" @click="review=undefined">{{ t('common.cancel') }}</el-button>
        <el-button :icon="noticeIcons[review.action]" type="primary" @click="act(review.action,true)">{{ t(actionLabels[review.action]) }}</el-button>
      </template>
    </PageDialog>
    <PageDialog v-else v-model="scheduling" :title="t('notice.confirmSchedule')" width="min(440px,94vw)" :before-close="done => !busy && done()">
      <p>{{ notice?.title }}</p>
      <el-date-picker v-model="scheduled" type="datetime" :disabled="!!busy" :placeholder="t('notice.selectTime')" :aria-label="t('notice.selectTime')" />
      <p class="muted">{{ t('notice.localZone', { zone: Intl.DateTimeFormat().resolvedOptions().timeZone }) }}</p>
      <template #footer>
        <el-button :icon="Close" :disabled="!!busy" @click="scheduling = false">{{ t('common.cancel') }}</el-button>
        <el-button :icon="Timer" type="primary" :loading="!!busy" :disabled="!scheduled" @click="act('schedule')">{{ t('notice.scheduleConfirm') }}</el-button>
      </template>
    </PageDialog>
  </PageDialog>
</template>
<style scoped>
:global(.notice-dialog .el-dialog__header) { display:flex; flex-wrap:wrap; align-items:center; gap:12px }
.notice-body { overflow-wrap:anywhere; color:var(--ink) }
.notice-body > p { margin-block:10px }
.actions :deep(.el-button) { margin-inline:0 }
.facts,.actions { display:flex; gap:8px 12px; flex-wrap:wrap; align-items:center }
.facts { font-size:13px; color:var(--muted) }
article h2 { margin-block:12px 6px; font-size:22px }
@media (width <= 480px) {
  .actions :deep(.el-button) { flex:1 1 42%; white-space:normal; height:auto; min-height:40px }
}
.actions:not(:empty) { justify-content:flex-end; border-top:1px solid var(--border); padding-top:14px; margin-top:14px }
</style>
