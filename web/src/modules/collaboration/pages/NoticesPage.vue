<script setup lang="ts">
import { Tag as TTag, Button as TButton } from 'tdesign-vue-next'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { inject, reactive, ref, watch } from 'vue'
import { routeLocationKey, routerKey } from 'vue-router'
import { pageStateKey } from '../../../hooks/workspaceState'
import { AddIcon as Plus, RefreshIcon as Refresh, SearchIcon as Search, BrowseIcon as View } from 'tdesign-icons-vue-next'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ClearableInput from '../../../components/ClearableInput.vue'
import SysDict from '../../../components/SysDict.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import ListPagination from '../../../components/ListPagination.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { dateTime } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { noticeId, noticeTheme, type Notice } from '../model/collaboration'
import { onPageVisit } from '../composables/useActivity'
import NoticeDetail from '../components/NoticeDetail.vue'
import NoticeDraft from '../components/NoticeDraft.vue'
import ReceiptList from '../components/ReceiptList.vue'
import ReceiptSummary from '../components/ReceiptSummary.vue'

const session = useSessionStore()
const route = inject(routeLocationKey, null)
const router = inject(routerKey, null)
const pageState = inject(pageStateKey, null)
const detailId = ref('')
watch(() => route?.query.detail, value => {
  detailId.value = noticeId(value) ? value : ''
}, { immediate: true })

function closeDetail() {
  detailId.value = ''
  refresh()
  if (route?.query.detail == null) return
  if (pageState?.replaceQuery) void pageState.replaceQuery({ detail: undefined })
  else void router?.replace({ path: route.path, query: { ...route.query, detail: undefined }, hash: route.hash })
}
const create = ref(!detailId.value && route?.query.action === 'new' && session.allowed('notice.create'))
const receipts = ref('')
const filters = reactive({ keyword: '', status: '', noticeType: '', priority: '' })
const { rows, total, page, size, load, changeSize, error, retry, retryable, loading, emptyText } =
  usePaginatedQuery<Notice>(() => '/notices', () => filters)
function refresh() {
  void load()
}
onPageVisit(refresh)
</script>
<template>
  <header class="page-heading">
    <h1>{{ t('notice.manage.title') }}</h1>
    <div class="heading-actions">
      <t-button theme="default" variant="outline" :loading="loading" @click="refresh"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
      <t-button theme="primary" v-if="session.allowed('notice.create')" @click="create = true"><template #icon><Plus /></template>{{ t('notice.create.title') }}</t-button>
    </div>
  </header>
  <form class="toolbar" @submit.prevent="load(1)">
    <ClearableInput v-model="filters.keyword" :prefix-icon="Search" :aria-label="t('notice.find')" :placeholder="t('notice.find')" />
    <SysDict v-model="filters.status" mode="select" code="notice_status" clearable :aria-label="t('notice.state')" :placeholder="t('records.allStatus')" />
    <SysDict v-model="filters.noticeType" mode="select" code="notice_type" clearable :aria-label="t('notice.type')" :placeholder="t('notice.type')" />
    <SysDict v-model="filters.priority" mode="select" code="notice_priority" clearable :aria-label="t('notice.priority')" :placeholder="t('notice.priority')" />
    <t-button theme="primary" type="submit"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
  </form>
  <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
  <section class="panel">
    <AdaptiveTable :loading="loading" row-key="id" :data="rows" :empty-text="emptyText" data-card-below="860">
      <RecordColumn :title="t('notice.titleLabel')" min-width="184" :ellipsis="false">
        <template #default="{row}">
          <t-button theme="default" variant="text" class="subject" :title="row.title" @click="detailId = row.id"><template #icon><View /></template>{{ row.title }}</t-button>
          <small class="truncate" v-if="row.scheduledAt && row.status === 'SCHEDULED'">{{ t('notice.scheduled', { time: dateTime(row.scheduledAt) }) }}</small>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('notice.type')" min-width="118"><template #default="{row}"><SysDict code="notice_type" :model-value="row.noticeType" /></template></RecordColumn>
      <RecordColumn :title="t('notice.priority')" min-width="98"><template #default="{row}"><SysDict code="notice_priority" :model-value="row.priority" /></template></RecordColumn>
      <RecordColumn :title="t('notice.state')" min-width="140">
        <template #default="{row}"><t-tag variant="light-outline" :theme="noticeTheme(row.status)" :data-state="row.status" data-tone="info">{{ t('status.' + row.status, {}, '—') }}</t-tag></template>
      </RecordColumn>
      <RecordColumn :title="t('notice.receiptMode')" min-width="174">
        <template #default="{row}">
          <SysDict code="receipt_mode" :model-value="row.receiptMode" />
          <small class="truncate" v-if="row.availableActions?.includes('viewReceipts')"><ReceiptSummary :counts="row as Notice" /></small>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('audit.updatedAt')" width="162">
        <template #default="{row}">{{ dateTime(row.updatedAt) }}</template>
      </RecordColumn>
      <RecordColumn fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')" :width="90">
        <template #default="{row}">
          <TableActionIcon action="detail" :label="t('notice.handle')" @click="detailId = row.id" />
          <TableActionIcon action="receipts" :label="t('notice.viewReceipts')" v-if="row.availableActions?.includes('viewReceipts')" @click="receipts = row.id" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
  </section>
  <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
  <NoticeDetail v-if="detailId" :key="detailId" :id="detailId" perspective="manage"
    @changed="refresh" @close="closeDetail" />
  <NoticeDraft v-if="create" @close="create = false" @saved="create = false; load(1)" />
  <ReceiptList v-if="receipts" :id="receipts" @close="receipts = ''" />
</template>
<style scoped>
small { display:block; color:var(--muted) }
.subject.t-button {
  height:auto; min-height:var(--td-comp-size-m); max-width:100%; padding-inline:4px;
  text-align:start; vertical-align:middle; white-space:normal; overflow-wrap:anywhere;
}
.subject :deep(.t-button__text) { white-space:normal; overflow-wrap:anywhere }
</style>
