<script setup lang="ts">
import NoticeDetail from './NoticeDetail.vue'
import TableEmpty from '../../components/TableEmpty.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { inject, ref, watch } from 'vue'
import { pageStateKey } from '../../hooks/workspaceState'
import { useRoute, useRouter } from 'vue-router'
import { ElButton, ElSwitch, ElInput, ElOption, ElTag } from 'element-plus'
import { DocumentChecked, Refresh, Search } from '@element-plus/icons-vue'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import SysDict from '../../components/SysDict.vue'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { useMainListRoom } from '../../hooks/useViewportRoom'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { request } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { t } from '../localization/messages'
import { categories, noticeId, businesses, extractNoticeId, resolveNotificationAction, unread, type Notification } from './model'
import { useSessionStore } from '../identity/stores/sessionStore'
import { useActivity, onPageVisit } from './activity'
import { useRequestError } from '../../hooks/useRequestError'

const feed = ref<HTMLElement>()
useMainListRoom(() => feed.value)
const showRequestError = useRequestError()
const session = useSessionStore()
const businessLabel = (code:string) => t('business.' + code, {}, code)
const deliveryLabel = (code:string) => session.dicts.notify_delivery_state?.find(item => item.value === code)?.label
  ?? t('delivery.' + code, {}, code)

const router = useRouter()
const notice = ref('')
const activity = useActivity()
const route = useRoute()
const owner = inject(pageStateKey, null)
function linkedCategory() {
  const value = route.query.category
  return typeof value === 'string' && categories.includes(value) ? value : ''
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
const colors = { PENDING: 'warning', SENT: 'primary', READ: 'info', CLOSED: 'success', ATTENTION: 'danger' } as const
const { rows, loading, error, retry, retryable, emptyText, load, total, page, size, changeSize } =
  usePaginatedQuery<Notification>(null, () => '/notifications', () => ({
    keyword:keyword.value.trim(), category:category.value, deliveryState: deliveryState.value, businessType: businessType.value, unreadOnly: unreadOnly.value,
  }))
watch(page, () => { if (feed.value) feed.value.scrollTop = 0 })
onPageVisit(load, activity.inbox)
watch([linkedCategory, () => route.query.unreadOnly], ([value, only]) => {
  category.value = value
  unreadOnly.value = only === 'true'
  void load(1)
})
watch(() => route.query.detail, id => { notice.value = noticeId(id) ? id : '' }, { immediate:true })
async function read(row?: Notification, open = false, group?:string) {
  if (busy.value) return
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
      <el-button :icon="Refresh" :loading="loading" @click="load()">{{ t('common.refresh') }}</el-button>
      <el-button :icon="DocumentChecked" :disabled="!!busy || !category" @click="read(undefined,false,category)">{{ t('messages.readCategory') }}</el-button>
      <el-button :icon="DocumentChecked" type="primary" :disabled="!!busy" :loading="busy === 'all'" @click="read()">{{ t('messages.readAll') }}</el-button>
    </div>
  </header>
  <div class="toolbar">
    <el-input v-model="keyword" clearable :placeholder="t('messages.search')" @keyup.enter="load(1)" @clear="load(1)" />
    <el-button :icon="Search" @click="load(1)">{{ t('common.search') }}</el-button>
    <AdaptiveSelect v-model="category" clearable :placeholder="t('messages.category.label')" :aria-label="t('messages.category.label')" @change="load(1)">
      <el-option v-for="item in categories" :key="item" :value="item" :label="t('messages.category.'+item)" />
    </AdaptiveSelect>
    <SysDict v-model="deliveryState" code="notify_delivery_state" mode="select" clearable
      :placeholder="t('messages.delivery')" :aria-label="t('messages.delivery')" @change="load(1)" />
    <AdaptiveSelect v-model="businessType" clearable :placeholder="t('wave.business')" :aria-label="t('wave.business')" @change="load(1)">
      <el-option v-for="type in businesses" :key="type" :value="type" :label="businessLabel(type)" />
    </AdaptiveSelect>
    <el-switch v-model="unreadOnly" :active-text="t('messages.onlyUnread')" @change="load(1)" />
  </div>
  <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
  <section ref="feed" class="panel feed" :aria-busy="loading">
    <TableEmpty v-if="!rows.length" :text="emptyText" />
    <article v-for="row in rows" :key="row.id">
      <div class="message">
        <header>
          <span v-if="row.category">{{ t('messages.category.' + row.category,{},row.category) }}</span>
          <el-tag :type="colors[row.deliveryState]">{{ deliveryLabel(row.deliveryState) }}</el-tag>
          <span :class="{ closed: row.businessClosed }">{{ t(row.businessClosed ? 'messages.closed' : 'messages.openBusiness') }}</span>
          <span>{{ businessLabel(row.businessType) }}</span>
          <time>{{ dateTime(row.createdAt) }}</time>
        </header>
        <h2>{{ row.title }}</h2>
        <p v-if="row.summary && row.summary !== row.title">{{ row.summary }}</p>
      </div>
      <div class="actions">
        <TableActionIcon action="read" :label="t('messages.markRead')" v-if="unread(row)" :disabled="!!busy" @click="read(row)" />
        <TableActionIcon action="detail" :label="t(extractNoticeId(row.targetPath) ? 'messages.latest' : 'messages.open')" v-if="resolveNotificationAction(row)" :disabled="!!busy" @click="read(row, true)" />
      </div>
    </article>
  </section>
  <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
  <NoticeDetail v-if="notice" :key="notice" :id="notice" perspective="mine" @close="closeNotice" />
</template>
<style scoped>
.feed { padding:4px var(--panel-inset); overflow-wrap:anywhere; overflow:auto }
.feed > .table-empty { height:100% }
article, header, .actions { display:flex; flex-wrap:wrap; align-items:center; gap:8px }
article { padding-block:14px; justify-content:space-between }
article+article { border-top:1px solid var(--hair) }
header { color:var(--muted); font-size:13px }
.message { flex:1 1 350px; min-width:0 }
.message h2 { font-size:16px; margin-block:5px 2px }
.message p { color:var(--text); white-space:pre-wrap }
.closed { color:var(--good) }
</style>
