<script setup lang="ts">
import { Button as TButton, MessagePlugin } from 'tdesign-vue-next'
import { SearchIcon as Search } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { onMounted, ref, shallowRef } from 'vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ClearableInput from '../../../components/ClearableInput.vue'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { CacheKeyItem, CacheKeyDetail, ClearSummary } from '../../../types/v1.generated'
import { ApiError, request } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { bytes, ttl, cacheGroupLabel, cacheTypeLabel } from '../model/monitorFormat'

const props = defineProps<{ group:string }>()
const emit = defineEmits<{ close:[]; changed:[] }>()
const session = useSessionStore()
const path = '/ops/cache/keys'
const keyword = ref('')
const applied = ref('')
const detail = shallowRef<CacheKeyDetail>()
const { busy, perform } = useRecordAction()
const { rows, page, size, total, emptyText, error, load, changeSize, retry, retryable, loading } =
  usePaginatedQuery<CacheKeyItem>(() => path, () => ({ groupCode:props.group, keyword:applied.value }))
onMounted(() => load())
const removable = (item:CacheKeyItem) => props.group !== 'session' && item.clearable && session.allowed('ops.manage')
function inspect(item:CacheKeyItem, remove = false) {
  if (!item.id || (remove && !removable(item))) return
  const url = path + '/' + encodeURIComponent(item.id)
  void perform(async () => {
    if (!remove) {
      try {
        detail.value = await request<CacheKeyDetail>(url)
      } catch (error) {
        if (!(error instanceof ApiError && error.status === 404)) throw error
        detail.value = undefined
        MessagePlugin.info(t('operations.cache.expiredRefresh'))
        await load(page.value)
      }
      return
    }
    const result = await request<ClearSummary>(url,{ method:'DELETE' })
    MessagePlugin.success(t('operations.cache.cleared',{ count:result.deletedCount }))
    detail.value = undefined
    emit('changed')
    await load(rows.value.length === 1 && page.value > 1 ? page.value - 1 : page.value)
  }, remove ? t('operations.cache.confirmKey',{key:item.name}) : undefined)
}
</script>
<template>
  <PageDialog :model-value="true" align-center width="min(920px,96vw)" :title="t('operations.cache.key') + ' · ' + cacheGroupLabel(group)" @close="emit('close')">
    <form class="toolbar" @submit.prevent="applied = keyword.trim(); load(1)">
      <ClearableInput v-model="keyword" :placeholder="t('operations.cache.search')" :aria-label="t('operations.cache.search')" />
      <t-button theme="default" variant="outline" type="submit" :loading="loading"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
    </form>
    <p v-if="group === 'session'">{{ t('wave.sessionProtection') }}</p>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :data="rows" row-key="id" :empty-text="emptyText">
      <RecordColumn col-key="name" min-width="180" :title="t('operations.cache.key')" />
      <RecordColumn col-key="type" :title="t('operations.cache.dataType')">
        <template #default="{row}">{{ cacheTypeLabel(row.type) }}</template>
      </RecordColumn>
      <RecordColumn :title="t('wave.bytes')"><template #default="{row}">{{ bytes(row.sizeBytes == null ? null : Number(row.sizeBytes)) }}</template></RecordColumn>
      <RecordColumn min-width="124" :title="t('operations.cache.ttl')"><template #default="{row}">{{ ttl(row.ttlSeconds == null ? null : Number(row.ttlSeconds)) }}</template></RecordColumn>
      <RecordColumn fixed="right" class-name="operation-column" :ellipsis="false" width="90" :title="t('common.actions')">
        <template #default="{row}">
          <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="inspect(row)" />
          <TableActionIcon action="delete" :label="t('common.delete')" v-if="removable(row)" :disabled="busy" @click="inspect(row,true)" />
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <PageDialog v-if="detail" :model-value="true" align-center width="min(520px,94vw)" :title="t('operations.cache.detail')" @close="detail = undefined">
      <div class="grid min-w-0 grid-cols-1 gap-2">
        <b>{{ detail.key?.name }} · {{ cacheTypeLabel(detail.key?.type) }}</b>
        <p>{{ t('operations.cache.masked') }}</p>
        <code class="block rounded-lg bg-[var(--sub)] p-3">{{ detail.maskedValue }}</code>
      </div>
    </PageDialog>
  </PageDialog>
</template>
<style scoped>code,b { overflow-wrap:anywhere; white-space:pre-wrap }</style>
