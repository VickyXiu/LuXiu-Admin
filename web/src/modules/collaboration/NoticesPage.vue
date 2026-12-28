<script setup lang="ts">
import TableActionIcon from '../../components/TableActionIcon.vue'
import { inject, reactive, ref, watch } from 'vue'
import { routeLocationKey, routerKey } from 'vue-router'
import { pageStateKey } from '../../hooks/workspaceState'
import { ElButton, ElLoadingDirective as vLoading, ElOption, ElTableColumn } from 'element-plus'
import { Plus, Refresh, Search, View } from '@element-plus/icons-vue'
import AdaptiveTable from '../../components/AdaptiveTable'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import ClearableInput from '../../components/ClearableInput.vue'
import SysDict from '../../components/SysDict.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import ListPagination from '../../components/ListPagination.vue'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { dateTime } from '../../utils/displayFormatters'
import { t } from '../localization/messages'
import { useSessionStore } from '../identity/stores/sessionStore'
import { noticeId, statuses, type Notice } from './model'
import { onPageVisit } from './activity'
import NoticeDetail from './NoticeDetail.vue'
import NoticeDraft from './NoticeDraft.vue'
import ReceiptList from './ReceiptList.vue'
import ReceiptSummary from './ReceiptSummary.vue'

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
  usePaginatedQuery<Notice>(null, () => '/notices', () => filters)
function refresh() {
  void load()
}
onPageVisit(refresh)
</script>
<template>
  <header class="page-heading">
    <h1>{{ t('notice.manage.title') }}</h1>
    <div class="heading-actions">
      <el-button :icon="Refresh" :loading="loading" @click="refresh">{{ t('common.refresh') }}</el-button>
      <el-button v-if="session.allowed('notice.create')" :icon="Plus" type="primary" @click="create = true">{{ t('notice.create.title') }}</el-button>
    </div>
  </header>
  <form class="toolbar" @submit.prevent="load(1)">
    <ClearableInput v-model="filters.keyword" :prefix-icon="Search" :aria-label="t('notice.find')" :placeholder="t('notice.find')" />
    <AdaptiveSelect v-model="filters.status" clearable :aria-label="t('notice.state')" :placeholder="t('records.allStatus')">
      <el-option v-for="status in statuses" :key="status" :label="t('status.' + status)" :value="status" />
    </AdaptiveSelect>
    <SysDict v-model="filters.noticeType" mode="select" code="notice_type" clearable :aria-label="t('notice.type')" :placeholder="t('notice.type')" />
    <SysDict v-model="filters.priority" mode="select" code="notice_priority" clearable :aria-label="t('notice.priority')" :placeholder="t('notice.priority')" />
    <el-button :icon="Search" type="primary" native-type="submit">{{ t('common.search') }}</el-button>
  </form>
  <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
  <section class="panel">
    <AdaptiveTable v-loading="loading" row-key="id" :data="rows" :empty-text="emptyText" data-card-below="860">
      <el-table-column :label="t('notice.titleLabel')" min-width="185">
        <template #default="{row}">
          <el-button link :icon="View" class="subject" :title="row.title" @click="detailId = row.id">{{ row.title }}</el-button>
          <small v-if="row.scheduledAt && row.status === 'SCHEDULED'">{{ t('notice.scheduled', { time: dateTime(row.scheduledAt) }) }}</small>
        </template>
      </el-table-column>
      <el-table-column :label="t('notice.type')" min-width="118"><template #default="{row}"><SysDict code="notice_type" :model-value="row.noticeType" /></template></el-table-column>
      <el-table-column :label="t('notice.priority')" min-width="98"><template #default="{row}"><SysDict code="notice_priority" :model-value="row.priority" /></template></el-table-column>
      <el-table-column :label="t('notice.state')" min-width="100">
        <template #default="{row}"><span class="status" :data-state="row.status">{{ t('status.' + row.status) }}</span></template>
      </el-table-column>
      <el-table-column :label="t('notice.receiptMode')" min-width="174">
        <template #default="{row}">
          <SysDict code="receipt_mode" :model-value="row.receiptMode" />
          <small v-if="row.availableActions?.includes('viewReceipts')"><ReceiptSummary :counts="row as Notice" /></small>
        </template>
      </el-table-column>
      <el-table-column :label="t('audit.updatedAt')" width="162">
        <template #default="{row}">{{ dateTime(row.updatedAt) }}</template>
      </el-table-column>
      <el-table-column fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')" :width="90">
        <template #default="{row}">
          <TableActionIcon action="detail" :label="t('notice.handle')" @click="detailId = row.id" />
          <TableActionIcon action="receipts" :label="t('notice.viewReceipts')" v-if="row.availableActions?.includes('viewReceipts')" @click="receipts = row.id" />
        </template>
      </el-table-column>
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
.subject { text-align:start; vertical-align:middle }
</style>
