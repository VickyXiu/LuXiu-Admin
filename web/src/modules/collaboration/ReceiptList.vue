<script setup lang="ts">
import { Close } from '@element-plus/icons-vue'
import { onMounted, ref } from 'vue'
import { ElButton, ElTableColumn } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveTable from '../../components/AdaptiveTable'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { useSessionStore } from '../identity/stores/sessionStore'
import type { PageResponse } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { t } from '../localization/messages'
import ReceiptSummary from './ReceiptSummary.vue'
import { useSnapshot } from './activity'
import type { Counts } from './model'

interface Receipt { userName: string; orgName?: string; confirmedAt: string }
const props = defineProps<{ id: string }>()
defineEmits<{ close: [] }>()
const { data, error, loading, load } = useSnapshot<Counts & PageResponse<Receipt>>('/notices/' + props.id + '/receipts')
const session = useSessionStore()
const page = ref(1)
const size = ref<number>()
function read(next = page.value) {
  if (size.value && size.value > session.pagination.maxSize) size.value = undefined
  page.value = next
  void load({ page: next, ...(size.value !== undefined && { pageSize: size.value }) })
}
onMounted(read)
</script>
<template>
  <PageDialog :model-value="true" width="min(740px,94vw)" :title="t('notice.receipts')" @close="$emit('close')">
    <ListQueryError :error="error" retryable @retry="read()" />
    <p v-if="loading">{{ t('common.loading') }}</p>
    <template v-else-if="data && !error">
      <ReceiptSummary :counts="data" />
      <AdaptiveTable :data="data.items" data-card-below="540" :empty-text="t('common.noRecords')">
        <el-table-column prop="userName" :label="t('space.realName')" />
        <el-table-column prop="orgName" :label="t('accounts.department')" />
        <el-table-column :label="t('notice.recordedAt')" min-width="170">
          <template #default="{ row }">{{ dateTime(row.confirmedAt) }}</template>
        </el-table-column>
      </AdaptiveTable>
      <ListPagination :total="data.total" :page="page" :size="data.pageSize ?? size ?? session.pagination.defaultSize" @change="read" @size="size = $event; read(1)" />
    </template>
    <template #footer><el-button :icon="Close" @click="$emit('close')">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
