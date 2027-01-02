<script setup lang="ts">
import { Tag as TTag, Button as TButton, DatePicker as TDatePicker, MessagePlugin } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { vNativeField } from '../../../components/nativeField'
import { computed, ref, type Component } from 'vue'
import { CheckIcon as Check, CloseCircleIcon as CircleClose, CloseIcon as Close, DeleteIcon as Delete, Edit1Icon as EditPen, SendIcon as Promotion, RefreshIcon as Refresh, RollbackIcon as RefreshLeft, SealIcon as Stamp, TicketIcon as Tickets, TimeIcon as Timer } from 'tdesign-icons-vue-next'
import { usePageGuard } from '../../../hooks/workspaceState'
import { PageDialog } from '../../../components/PageOverlays'
import SysDict from '../../../components/SysDict.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { ApiError, request } from '../../../utils/apiClient'
import { dateTime, relationName } from '../../../utils/displayFormatters'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import AuditActor from '../../operations/components/AuditActor.vue'
import NoticeContent from './NoticeContent.vue'
import { useActivity, onPageVisit, useSnapshot } from '../composables/useActivity'
import { actionLabels, command, type Action, noticeTheme, type Notice } from '../model/collaboration'
import NoticeFiles from './NoticeFiles.vue'
import NoticeTranslations from './NoticeTranslations.vue'
import type { PublishPreview } from '../../../types/v1.generated'
import NoticeDraft from './NoticeDraft.vue'
import ReceiptSummary from './ReceiptSummary.vue'
import ReceiptList from './ReceiptList.vue'
import { useRequestError } from '../../../hooks/useRequestError'

const showRequestError = useRequestError()

const session = useSessionStore()
const activity = useActivity()
const props = defineProps<{ id: string; perspective: 'manage' | 'mine' }>()
const emit = defineEmits<{ close: []; changed: [] }>()
const managing = computed(() => props.perspective === 'manage')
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
const preparing = ref(true)
async function refresh() {
  if (editing.value || busy.value || review.value || scheduling.value || translations.value?.active) return
  const ready = await load()
  preparing.value = false
  if (ready && props.perspective === 'mine') {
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
    MessagePlugin.warning(t('notice.invalidSchedule'))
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
        MessagePlugin.warning(t('error.NOTICE_CONTENT_CONFLICT'))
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
      await confirmAction(t('notice.confirmAction', { title: row.title, action: t(actionLabels[action], {}, '—'), impact: '' }),
        t('form.confirm'), t(actionLabels[action], {}, '—'))
    }
    const { path, method, body } = command(action, row, scheduled.value?.toISOString())
    await request(path, { method, body })
    activity.changed()
    scheduling.value = false
    MessagePlugin.success(t('common.done'))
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
  <PageDialog :model-value="true" :preparing="preparing" align-center width="min(780px,94vw)" class="notice-dialog"
    :title="dialogTitle" :before-close="close">
    <template #header="{ titleId, titleClass }">
      <span :id="titleId" :class="titleClass">{{ dialogTitle }}</span>
      <t-button theme="default" variant="outline" :loading="loading" :disabled="!!busy" @click="refresh"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
    </template>
    <ListQueryError :error="error" retryable @retry="refresh" />
    <article v-if="notice && !error" class="notice-body">
      <header class="facts">
        <t-tag variant="light-outline" v-if="managing" :theme="noticeTheme(notice.status)" :data-state="notice.status" data-tone="info">{{ t('status.' + notice.status, {}, '—') }}</t-tag>
        <SysDict code="notice_type" :model-value="notice.noticeType" />
        <SysDict code="notice_priority" :model-value="notice.priority" />
        <span v-if="managing && notice.contentVersion != null">{{ t('notice.revision', { number: notice.contentVersion }) }}</span>
      </header>
      <h2>{{ notice.title }}</h2>
      <div class="facts">
        <AuditActor v-if="notice.createdByName || notice.createdByType" :name="relationName(undefined, notice.createdByName)" :type="notice.createdByType" />
        <span v-if="notice.publishedAt">{{ t('notice.publishedAt', { time: dateTime(notice.publishedAt) }) }}</span>
        <span v-else-if="managing && notice.scheduledAt">{{ t('notice.scheduled', { time: dateTime(notice.scheduledAt) }) }}</span>
        <span v-else-if="managing && notice.updatedAt">{{ t('audit.updatedAt') }} · {{ dateTime(notice.updatedAt) }}</span>
        <span v-if="managing && notice.approvedAt">{{ [t('status.APPROVED'), relationName(undefined, notice.approvedByName), dateTime(notice.approvedAt)].filter(Boolean).join(' · ') }}</span>
      </div>
      <p v-if="managing && notice.readCount != null && notice.unreadCount != null">{{ t('wave.readStats',{read:notice.readCount,unread:notice.unreadCount}) }}</p>
      <p v-if="props.perspective === 'mine'">{{ t(notice.read ? 'inbox.read' : 'inbox.unread') }} {{ notice.readAt ? dateTime(notice.readAt) : '' }}</p>
      <NoticeFiles v-if="notice.attachments?.length" :items="notice.attachments" :notice-id="notice.id" />
      <NoticeContent :content="notice.content" :format="notice.contentFormat" />
      <div class="facts">
        <template v-if="managing">
          <SysDict code="notice_publish_mode" :model-value="notice.publishMode" />
          <span>{{ t('audience.' + notice.audienceType, {}, '—') }} {{ notice.audienceIds?.length || '' }}</span>
        </template>
        <SysDict code="receipt_mode" :model-value="notice.receiptMode" />
        <span v-if="notice.confirmed">{{ [t('notice.confirmed'), notice.confirmedAt && dateTime(notice.confirmedAt)].filter(Boolean).join(' · ') }}</span>
        <ReceiptSummary v-if="managing && actions.includes('viewReceipts')" :counts="notice" />
      </div>
      <p v-if="managing && notice.remark && session.allowed('notice.view')">{{ t('platform.remark') }} · {{ notice.remark }}</p>
      <footer class="actions">
        <NoticeTranslations ref="translations" :disabled="loading || !!busy" v-if="actions.includes('edit') && session.allowed('notice.edit')" :id="notice.id" @saved="activity.changed(); saved()" />
        <t-button v-for="action in actions" :key="action"
          :theme="['withdraw','delete'].includes(action) ? 'danger' : ['approve','publish','confirmReceipt'].includes(action) ? 'primary' : 'default'"
          :variant="['approve','publish','confirmReceipt'].includes(action) ? 'base' : 'outline'" :loading="busy === action" :disabled="loading || !!busy"
          @click="act(action)"><template #icon><component :is="noticeIcons[action]" /></template>{{ t(actionLabels[action], {}, '—') }}</t-button>
      </footer>
      <NoticeDraft v-if="editing" :notice="editing" @close="editing = undefined" @saved="saved" />
      <ReceiptList v-if="receipts" :id="notice.id" @close="receipts = false" />
    </article>
    <PageDialog v-if="review" :model-value="true" :title="t('wave.audienceCheck')" width="min(680px,94vw)" @close="review=undefined">
      <div class="grid grid-cols-1 gap-3">
        <h3>{{ notice?.title }}</h3>
        <p>{{ t('audience.' + notice?.audienceType, {}, '—') }} · <strong>{{ t('notice.previewReach',{count:review.impact.recipientCount ?? '—'}) }}</strong></p>
        <p v-if="review.action === 'schedule'">{{ t('notice.scheduled',{time:scheduled ? dateTime(scheduled.toISOString()) : '—'}) }}</p>
        <p>{{ t('wave.excluded',{count:review.impact.excludedCount ?? 0,disabled:review.impact.excluded?.DISABLED ?? 0,outside:review.impact.excluded?.OUTSIDE_AUDIENCE ?? 0}) }}</p>
        <div v-for="group in (['departments','roles'] as const)" :key="group">
          <h4>{{ t(group === 'roles' ? 'audience.ROLE' : 'audience.ORG') }}</h4>
          <div class="facts"><span v-for="part in review.impact[group]" :key="part.id">{{ [relationName(part.id, part.name), part.count != null && String(part.count)].filter(Boolean).join(' · ') || '—' }}</span>
            <span v-if="!review.impact[group]?.length">—</span></div>
        </div>
        <h4>{{ t('notice.recipients') }} <small v-if="review.impact.truncated">{{ t('wave.sample') }}</small></h4>
        <div class="facts"><span v-for="person in review.impact.recipients" :key="person.id">{{ [relationName(person.id, person.realName), relationName(undefined, person.orgName)].filter(Boolean).join(' · ') || '—' }}</span></div>
        <p class="muted">{{ t('wave.estimate') }}</p>
      </div>
      <template #footer>
        <t-button theme="default" variant="outline" @click="review=undefined"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
        <t-button theme="primary" @click="act(review.action,true)"><template #icon><component :is="noticeIcons[review.action]" /></template>{{ t(actionLabels[review.action], {}, '—') }}</t-button>
      </template>
    </PageDialog>
    <PageDialog v-else v-model="scheduling" :title="t('notice.confirmSchedule')" width="min(440px,94vw)" :before-close="done => !busy && done()">
      <div class="grid grid-cols-1 gap-3">
        <p>{{ notice?.title }}</p>
        <t-date-picker class="w-full" v-native-field :popup-props="{ overlayClassName: 'form-date-options' }" v-model="scheduled" enable-time-picker value-type="Date" :disabled="!!busy" :placeholder="t('notice.selectTime')" :aria-label="t('notice.selectTime')" />
        <p class="muted">{{ t('notice.localZone', { zone: Intl.DateTimeFormat().resolvedOptions().timeZone }) }}</p>
      </div>
      <template #footer>
        <t-button theme="default" variant="outline" :disabled="!!busy" @click="scheduling = false"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
        <t-button theme="primary" :loading="!!busy" :disabled="!scheduled" @click="act('schedule')"><template #icon><Timer /></template>{{ t('notice.scheduleConfirm') }}</t-button>
      </template>
    </PageDialog>
  </PageDialog>
</template>
<style scoped>
:global(.notice-dialog .t-dialog__header) { display:flex; flex-wrap:wrap; align-items:center; gap:12px }
.notice-body { overflow-wrap:anywhere; color:var(--ink) }
.notice-body > p { margin-block:12px }
.actions :deep(.t-button) { margin-inline:0 }
.facts,.actions { display:flex; gap:8px 12px; flex-wrap:wrap; align-items:center }
.facts { font-size:var(--td-font-size-body-small); color:var(--muted) }
article h2 { margin-block:12px 8px; font-size:22px }
@media (width <= 480px) {
  .actions :deep(.t-button) { flex:1 1 42%; white-space:normal; height:auto; min-height:40px }
}
.actions:not(:empty) { justify-content:flex-end; border-top:1px solid var(--border); padding-top:16px; margin-top:16px }
</style>
