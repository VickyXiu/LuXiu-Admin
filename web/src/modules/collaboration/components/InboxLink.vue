<script setup lang="ts">
import { onKeyStroke } from '@vueuse/core'
import { Button as TButton, Popup as TPopup } from 'tdesign-vue-next'
import { computed, defineAsyncComponent, onBeforeUnmount, ref, useId, watch } from 'vue'
import { useRouter } from 'vue-router'
import { request } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { useRequestError } from '../../../hooks/useRequestError'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import ListQueryError from '../../../components/ListQueryError.vue'
import TableEmpty from '../../../components/TableEmpty.vue'
import { resolveNotificationAction, unread, type Notification } from '../model/collaboration'
import { NotificationIcon as Bell, CheckDoubleIcon as DocumentChecked, ViewListIcon as List, RefreshIcon as Refresh, BrowseIcon as View } from 'tdesign-icons-vue-next'
import { t } from '../../configuration/composables/messageStore'
import { useActivity, useSnapshot } from '../composables/useActivity'
import { useRefresh } from '../composables/useRefresh'

const NoticeDetail = defineAsyncComponent(() => import('./NoticeDetail.vue'))
const activity = useActivity()
const { inbox, unreadCount } = activity
const session = useSessionStore()
const router = useRouter()
const notice = ref('')
const showError = useRequestError()
const panelId = useId()
const trigger = ref<InstanceType<typeof TButton>>()
const open = ref(false)
const busy = ref(false)
const { data: list, loading, error: listError, load: loadList } = useSnapshot<{items:Notification[]}>('/notifications')
let generation = 0

const { data, load, error, replace } = useSnapshot<{ unreadCount: number }>('/notifications/unread-count')
useRefresh(load)
watch(inbox, () => {
  if (open.value) refreshList()
  if (unreadCount.value == null) void load()
  else replace({ unreadCount: unreadCount.value })
})
const count = computed(() => data.value?.unreadCount ?? 0)
watch(count, value => { activity.inboxBadge.value = value }, { immediate:true })
const label = computed(() => t('messages.center.title') + ' · ' + (error.value || t('messages.unreadCount', { count: count.value })))

function notificationLabel(row: Notification) {
  const options = row.category ? session.dicts.notify_category : session.dicts.notify_delivery_state
  return options?.find(item => item.value === (row.category || row.deliveryState))?.label?.trim() || '—'
}
function refreshList() {
  void loadList({ page:1, pageSize:Math.min(8,session.pagination.maxSize), unreadOnly:true })
}
function refresh() {
  void load()
  refreshList()
}
function close() {
  generation++
  open.value = false
}
onKeyStroke('Escape', () => {
  if (!open.value) return
  close()
  trigger.value?.$el?.focus()
}, { target: document })
watch(open, visible => { if (visible) refreshList() })
watch([router.currentRoute, () => session.tenant?.id, () => session.switching], () => { close(); notice.value = '' })
onBeforeUnmount(close)
function visit(target:string) {
  close()
  return router.push(target)
}
async function read(row?:Notification, navigate=false) {
  if (busy.value) return
  const target = navigate && row ? resolveNotificationAction(row) : undefined
  if (navigate && !target) return
  const ticket = generation
  const epoch = session.epoch
  busy.value = true
  try {
    if (!row || unread(row)) {
      await request(row ? '/notifications/' + row.id + '/read' : '/notifications/read-all', {method:'POST'})
      if (epoch !== session.epoch) return
      activity.read()
    }
    if (!target || generation !== ticket) return
    if (target.kind === 'notice-dialog') {
      close()
      notice.value = target.id
    } else await visit(target.path)
  } catch (e) { showError(e) }
  finally { busy.value = false }
}
</script>

<template>
  <t-popup trigger="click" placement="bottom" destroy-on-close :visible="open"
    overlay-inner-class-name="workspace-popover" @visible-change="$event ? open = true : close()">
    <t-button variant="text" class="icon-button inbox-link" ref="trigger" aria-haspopup="dialog"
      :aria-expanded="open" :aria-controls="open ? panelId : undefined" :aria-label="label" :title="label">
      <template #icon><Bell /></template>
      <span class="inbox-count" v-if="count || error" aria-hidden="true">{{ error ? '!' : count > 99 ? '99+' : count }}</span>
    </t-button>
    <template #content>
      <section v-if="open" :id="panelId" tabindex="-1" @vue:mounted="$event.el?.focus({ preventScroll: true })" role="dialog" :aria-label="t('messages.preview')" class="inbox-preview">
        <header>
          <strong>{{ t('messages.preview') }}</strong>
          <span>{{ t('messages.unreadCount',{count}) }}</span>
          <t-button variant="text" class="mark-all" :disabled="!count || busy" @click="read()"><template #icon><component :is="DocumentChecked" /></template>{{ t('messages.readAll') }}</t-button>
          <t-button variant="text" class="icon-button" :aria-label="t('common.refresh')" :disabled="busy || loading" @click="refresh"><template #icon><component :is="Refresh" /></template></t-button>
        </header>
        <div class="feed" :aria-busy="loading">
          <p v-if="loading" role="status">{{ t('common.loading') }}</p>
          <ListQueryError v-else-if="listError" :error="listError" retryable @retry="refreshList" />
          <TableEmpty v-else-if="!list?.items?.length" />
          <article v-else v-for="row in list.items" :key="row.id" :class="{ unread:unread(row) }">
            <div class="meta">
              <span>{{ notificationLabel(row) }}</span>
              <time>{{ dateTime(row.createdAt) }}</time>
            </div>
            <h3>{{ row.title }}</h3>
            <p v-if="row.summary && row.summary !== row.title">{{ row.summary }}</p>
            <div class="actions">
              <t-button variant="text" :disabled="busy || !unread(row)" @click="read(row)"><template #icon><component :is="DocumentChecked" /></template>{{ t('messages.markRead') }}</t-button>
              <t-button variant="text" :disabled="busy || !resolveNotificationAction(row)" @click="read(row,true)"><template #icon><component :is="View" /></template>{{ t('messages.go') }}</t-button>
            </div>
          </article>
        </div>
        <t-button variant="text" class="all-messages" :disabled="busy" @click="visit('/messages')"><template #icon><component :is="List" /></template>{{ t('messages.viewAll') }}</t-button>
      </section>
    </template>
  </t-popup>
  <NoticeDetail v-if="notice" :key="notice" :id="notice" perspective="mine" @close="notice = ''" />
</template>

<style scoped>
.inbox-link { position:relative }
.inbox-link :deep(> span) { display:contents }
.inbox-count { position:absolute; inset-block-start:0; inset-inline-end:0; background:var(--action); color:var(--lx-accent-ink); font-size:10px; line-height:16px; min-width:16px; border-radius:8px; text-align:center; padding:0 4px }
.inbox-preview {
  width:min(380px,calc(100dvw - 24px)); max-height:calc(100dvh - 84px);
  display:flex; flex-direction:column; overflow:hidden; border:1px solid var(--border); border-radius:12px;
  background:var(--panel); color:var(--ink); box-shadow:0 12px 36px color-mix(in srgb,var(--ink) 14%,transparent);
  font-size:var(--td-font-size-body-small); outline:none; overflow-wrap:anywhere;
}
header,.meta,.actions { display:flex; align-items:center; gap:8px }
header { padding:12px 12px 12px 16px; border-bottom:1px solid var(--hair); flex-wrap:wrap; gap:8px }
header strong { font-size:16px }
header > span,time,article p,.actions { color:var(--muted) }
.inbox-preview .t-button--variant-text:not(.icon-button) {
  padding:4px 8px; height:auto; min-height:32px; border-radius:8px; font-size:var(--td-font-size-body-small);
}
.mark-all { margin-inline-start:auto }
.feed { overflow:auto; max-height:380px; overscroll-behavior:contain; border-block-end:1px solid var(--border) }
.feed > p,.feed :deep(.table-empty) { width:100%; padding:28px 0; text-align:center }
article { padding:8px 16px; border-bottom:1px solid var(--hair) }
.meta { font-size:var(--td-font-size-body-small) }
.meta span { background:var(--sub); color:var(--muted); padding:4px 8px; border-radius:4px }
.unread .meta::before { content:''; width:8px; height:8px; border-radius:50%; background:var(--action) }
time { margin-inline-start:auto }
h3 { font-size:var(--td-font-size-body-medium); line-height:1.5; margin:8px 0 0; font-weight:500 }
.unread h3 { font-weight:700 }
article p { margin:4px 0 0; display:-webkit-box; -webkit-line-clamp:2; -webkit-box-orient:vertical; overflow:hidden; line-height:1.55 }
.actions { justify-content:flex-end; flex-wrap:wrap; gap:8px }
.actions:not(:empty) { margin-top:8px }
.all-messages.t-button { flex:none; margin:8px; font-weight:600 }
</style>
