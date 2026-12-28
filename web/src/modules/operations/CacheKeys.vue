<script setup lang="ts">
import { Search } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { onMounted, ref, shallowRef } from 'vue'
import { ElButton, ElMessage, ElTableColumn } from 'element-plus'
import AdaptiveTable from '../../components/AdaptiveTable'
import ClearableInput from '../../components/ClearableInput.vue'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { useRecordAction } from '../../hooks/useRecordAction'
import type { CacheKeyItem, CacheKeyDetail, ClearSummary } from '../../types/v1.generated'
import { ApiError, request } from '../../utils/apiClient'
import { t } from '../localization/messages'
import { useSessionStore } from '../identity/stores/sessionStore'
import { bytes, ttl, cacheGroupLabel, cacheTypeLabel } from './monitorFormat'

const props = defineProps<{ group:string }>()
const emit = defineEmits<{ close:[]; changed:[] }>()
const session = useSessionStore()
const path = '/ops/cache/keys'
const keyword = ref('')
const applied = ref('')
const detail = shallowRef<CacheKeyDetail>()
const { busy, perform } = useRecordAction()
const { rows, page, size, total, emptyText, error, load, changeSize, retry, retryable, loading } =
  usePaginatedQuery<CacheKeyItem>(null, () => path, () => ({ groupCode:props.group, keyword:applied.value }))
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
        ElMessage.info(t('operations.cache.expiredRefresh'))
        await load(page.value)
      }
      return
    }
    const result = await request<ClearSummary>(url,{ method:'DELETE' })
    ElMessage.success(t('operations.cache.cleared',{ count:result.deletedCount }))
    detail.value = undefined
    emit('changed')
    await load(rows.value.length === 1 && page.value > 1 ? page.value - 1 : page.value)
  }, remove ? t('operations.cache.confirmKey',{key:item.name}) : undefined)
}
</script>
<template>
  <PageDialog :model-value="true" append-to-body align-center width="min(920px,96vw)" :title="t('operations.cache.key') + ' · ' + cacheGroupLabel(group)" @close="emit('close')">
    <form class="toolbar" @submit.prevent="applied = keyword.trim(); load(1)">
      <ClearableInput v-model="keyword" :placeholder="t('operations.cache.search')" :aria-label="t('operations.cache.search')" />
      <el-button :icon="Search" native-type="submit" :loading="loading">{{ t('common.search') }}</el-button>
    </form>
    <p v-if="group === 'session'">{{ t('wave.sessionProtection') }}</p>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :data="rows" row-key="id" :empty-text="emptyText">
      <el-table-column prop="name" min-width="180" :label="t('operations.cache.key')" />
      <el-table-column prop="type" :label="t('operations.cache.dataType')">
        <template #default="{row}">{{ cacheTypeLabel(row.type) }}</template>
      </el-table-column>
      <el-table-column :label="t('wave.bytes')"><template #default="{row}">{{ bytes(row.sizeBytes == null ? null : Number(row.sizeBytes)) }}</template></el-table-column>
      <el-table-column min-width="124" :label="t('operations.cache.ttl')"><template #default="{row}">{{ ttl(row.ttlSeconds == null ? null : Number(row.ttlSeconds)) }}</template></el-table-column>
      <el-table-column fixed="right" class-name="operation-column" :show-overflow-tooltip="false" width="90" :label="t('common.actions')">
        <template #default="{row}">
          <TableActionIcon action="detail" :label="t('common.detail')" :disabled="busy" @click="inspect(row)" />
          <TableActionIcon action="delete" :label="t('common.delete')" v-if="removable(row)" :disabled="busy" @click="inspect(row,true)" />
        </template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <PageDialog v-if="detail" :model-value="true" append-to-body align-center width="min(520px,94vw)" :title="t('operations.cache.detail')" @close="detail = undefined">
      <b>{{ detail.key?.name }} · {{ cacheTypeLabel(detail.key?.type) }}</b>
      <p>{{ t('operations.cache.masked') }}</p>
      <code>{{ detail.maskedValue }}</code>
    </PageDialog>
  </PageDialog>
</template>
<style scoped>code,b { overflow-wrap:anywhere; white-space:pre-wrap }</style>
