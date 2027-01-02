<script setup lang="ts">
import { Button as TButton, Input as TInput, Switch as TSwitch, Tag as TTag } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import NoticeDetail from '../components/NoticeDetail.vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { inject, ref, watch } from 'vue'
import { pageStateKey } from '../../../hooks/workspaceState'
import { useRoute, useRouter } from 'vue-router'
import { TaskCheckedIcon as DocumentChecked, RefreshIcon as Refresh, SearchIcon as Search } from 'tdesign-icons-vue-next'
import SysDict from '../../../components/SysDict.vue'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { request } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
import { noticeId, extractNoticeId, resolveNotificationAction, unread, type Notification } from '../model/collaboration'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { useActivity, onPageVisit } from '../composables/useActivity'
import { useRequestError } from '../../../hooks/useRequestError'

const feed = ref<{ setScrollTop: (top:number) => void }>()
const showRequestError = useRequestError()
const session = useSessionStore()
function messageLabel(dictionary:string, key:string, value?:string | null) {
  return session.dicts[dictionary]?.find(item => item.value === value)?.label?.trim() || t(key + value, {}, '—')
}

const router = useRouter()
const notice = ref('')
const activity = useActivity()
const unreadCount = activity.inboxBadge
const route = useRoute()
const owner = inject(pageStateKey, null)
function linkedCategory() {
  const value = route.query.category
  return typeof value === 'string' && session.dicts.notify_category?.some(item => item.value === value && Number(item.status) !== 2) ? value : ''
}
function closeNotice() {
  notice.value = ''
  if (route.query.detail == null) return
  if (owner?.replaceQuery) void owner.replaceQuery({ detail:undefined })
  else void router.replace({ path:route.path, query:{ ...route.query, detail:undefined }, hash:route.hash })
}
const keyword = ref('')
const category = ref(linkedCategory())
const deliveryState = ref('')
const businessType = ref('')
const unreadOnly = ref(route.query.unreadOnly === 'true')
const busy = ref('')
const colors: Record<string, 'warning'|'primary'|'default'|'success'|'danger'> = { PENDING: 'warning', SENT: 'primary', READ: 'default', CLOSED: 'success', ATTENTION: 'danger' }
const { rows, loading, error, retry, retryable, emptyText, load, total, page, size, changeSize } =
  usePaginatedQuery<Notification>(() => '/notifications', () => ({
    keyword:keyword.value.trim(), category:category.value, deliveryState: deliveryState.value, businessType: businessType.value, unreadOnly: unreadOnly.value,
  }))
watch(page, () => feed.value?.setScrollTop(0))
onPageVisit(load, activity.inbox)
watch([linkedCategory, () => route.query.unreadOnly], ([value, only]) => {
  category.value = value
  unreadOnly.value = only === 'true'
  void load(1)
})
watch(() => route.query.detail, id => { notice.value = noticeId(id) ? id : '' }, { immediate:true })
async function read(row?: Notification, open = false, group?:string) {
  if (busy.value || (!row && !group && !unreadCount.value)) return
  const target = open && row ? resolveNotificationAction(row) : undefined
  const origin = router.currentRoute.value
  busy.value = row?.id ?? 'all'
  try {
    if (!row || unread(row)) {
      await request(row ? '/notifications/' + row.id + '/read' : '/notifications/read-all', { method: 'POST', ...(group ? {body:{category:group}} : {}) })
      activity.read()
    }
    if (!target || origin !== router.currentRoute.value) return
    if (target.kind === 'notice-dialog') notice.value = target.id
    else await router.push(target.path)
  } catch (e) { showRequestError(e) }
  finally { busy.value = '' }
}
</script>
<template>
  <header class="page-heading">
    <h1>{{ t('messages.center.title') }}</h1>
    <div class="heading-actions">
      <t-button theme="default" variant="outline" :loading="loading" @click="load()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
      <t-button theme="default" variant="outline" :disabled="!!busy || !category" @click="read(undefined,false,category)"><template #icon><DocumentChecked /></template>{{ t('messages.readCategory') }}</t-button>
      <t-button theme="primary" :disabled="!unreadCount || !!busy" :loading="busy === 'all'" @click="read()"><template #icon><DocumentChecked /></template>{{ t('messages.readAll') }}</t-button>
    </div>
  </header>
  <div class="toolbar">
    <t-input v-native-field v-model="keyword" clearable :placeholder="t('messages.search')" @keyup.enter="load(1)" @clear="load(1)" />
    <t-button theme="primary" @click="load(1)"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
    <SysDict mode="select" code="notify_category" v-model="category" clearable :placeholder="t('messages.category.label')" :aria-label="t('messages.category.label')" @change="load(1)" />
    <SysDict v-model="deliveryState" code="notify_delivery_state" mode="select" clearable
      :placeholder="t('messages.delivery')" :aria-label="t('messages.delivery')" @change="load(1)" />
    <SysDict mode="select" code="notify_business_type" v-model="businessType" clearable :placeholder="t('wave.business')" :aria-label="t('wave.business')" @change="load(1)" />
    <label class="inline-flex items-center gap-2"><t-switch v-model="unreadOnly" role="switch" :aria-checked="unreadOnly" :aria-label="t('messages.onlyUnread')" @change="load(1)" />{{ t('messages.onlyUnread') }}</label>
  </div>
  <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
  <section class="panel feed" :aria-busy="loading">
    <AdaptiveTable ref="feed" :data="rows" :loading="loading" :empty-text="emptyText">
      <RecordColumn :title="t('common.message')" min-width="232">
        <template #default="{ row }">
          <strong>{{ row.title }}</strong>
          <small v-if="row.summary && row.summary !== row.title" class="block truncate text-muted">{{ row.summary }}</small>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('messages.category.label')" min-width="148">
        <template #default="{ row }"><t-tag variant="light-outline" theme="primary" data-tone="violet">{{ messageLabel('notify_category','messages.category.',row.category) }}</t-tag></template>
      </RecordColumn>
      <RecordColumn :title="t('messages.delivery')" min-width="152">
        <template #default="{ row }">
          <t-tag variant="light-outline" :theme="colors[row.deliveryState] ?? 'primary'" data-tone="info">{{ messageLabel('notify_delivery_state','delivery.',row.deliveryState) }}</t-tag>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('wave.business')" min-width="164">
        <template #default="{ row }">{{ messageLabel('notify_business_type','business.',row.businessType) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('common.status')" min-width="148">
        <template #default="{ row }">
          <t-tag variant="light-outline" :theme="row.businessClosed ? 'default' : 'primary'" data-tone="info">{{ t(row.businessClosed ? 'messages.closed' : 'messages.openBusiness') }}</t-tag>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('common.time')" min-width="176">
        <template #default="{ row }">{{ dateTime(row.createdAt) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('common.actions')" width="112" class-name="operation-column" fixed="right">
        <template #default="{ row }">
          <TableActionIcon action="read" :label="t('messages.markRead')" :disabled="!!busy || !unread(row as Notification)" @click="read(row as Notification)" />
          <TableActionIcon action="detail" :label="t(extractNoticeId(row.targetPath) ? 'messages.latest' : 'messages.open')" v-if="resolveNotificationAction(row as Notification)" :disabled="!!busy" @click="read(row as Notification, true)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
  </section>
  <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
  <NoticeDetail v-if="notice" :key="notice" :id="notice" perspective="mine" @close="closeNotice" />
</template>
