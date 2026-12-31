<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { CloseIcon as Close } from 'tdesign-icons-vue-next'
import { onMounted, ref } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import type { PageResponse } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
import ReceiptSummary from './ReceiptSummary.vue'
import { useSnapshot } from '../composables/useActivity'
import type { Counts } from '../model/collaboration'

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
        <RecordColumn col-key="userName" :title="t('space.realName')" />
        <RecordColumn col-key="orgName" :title="t('accounts.department')" />
        <RecordColumn :title="t('notice.recordedAt')" min-width="170">
          <template #default="{ row }">{{ dateTime(row.confirmedAt) }}</template>
        </RecordColumn>
      </AdaptiveTable>
      <ListPagination :total="data.total" :page="page" :size="data.pageSize ?? size ?? session.pagination.defaultSize" @change="read" @size="size = $event; read(1)" />
    </template>
    <template #footer><t-button theme="default" variant="outline" @click="$emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
