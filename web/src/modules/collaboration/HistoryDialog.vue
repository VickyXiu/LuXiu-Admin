<script setup lang="ts">
import { Close, Search } from '@element-plus/icons-vue'
import { onMounted, reactive, ref } from 'vue'
import { ElButton, ElInput, ElSelect, ElOption, ElTableColumn } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import AdaptiveTable from '../../components/AdaptiveTable'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { t } from '../localization/messages'
import { dateTime } from '../../utils/displayFormatters'
import type { Row } from '../../utils/apiClient'

const props = defineProps<{ locks?:boolean }>()
const emit = defineEmits<{close:[]}>()
const filters = reactive({keyword:'',userId:'',locked:undefined as boolean|undefined})
const applied = ref<Row>({})
const columns = props.locks
  ? {account:'identity.login.username',userId:'wave.userId',locked:'common.status',reason:'common.reason',createdAt:'wave.lockTime',lockedUntil:'wave.end',unlockedAt:'wave.releaseTime',updatedByName:'wave.operator'}
  : {tenantId:'wave.tenantId',days:'wave.daysBefore',deadline:'wave.deadline',channel:'wave.channel',queuedAt:'wave.queue'}
const { rows, total, page, size, changeSize, load, emptyText, error, retry, retryable, loading } = usePaginatedQuery(null,
  () => props.locks ? '/users/lock-history' : '/expiry-reminders/deliveries', () => applied.value)
onMounted(() => load())
function search() {
  applied.value = {...filters}
  void load(1)
}
function display(key:string,row:Row) {
  const value = row[key]
  if (key === 'locked') return t(value ? 'wave.locked' : 'wave.released')
  if (key === 'channel') return t('wave.'+value,{},value)
  if (['createdAt','lockedUntil','unlockedAt','deadline','queuedAt'].includes(key)) return value ? dateTime(value) : '—'
  return value ?? '—'
}
</script>
<template>
  <PageDialog :model-value="true" :title="t(locks ? 'wave.lockHistory':'wave.deliveries')" width="min(1100px,94vw)" @close="emit('close')">
    <form v-if="locks" class="toolbar" @submit.prevent="search">
      <el-input v-model="filters.keyword" clearable :placeholder="t('space.search')" />
      <el-input v-model.trim="filters.userId" clearable pattern="[1-9][0-9]{0,18}" :placeholder="t('wave.userId')" />
      <el-select v-model="filters.locked" clearable :value-on-clear="undefined" :placeholder="t('common.status')">
        <el-option v-for="item in [true,false]" :key="String(item)" :value="item" :label="t(item?'wave.locked':'wave.released')" />
      </el-select>
      <el-button :icon="Search" native-type="submit" type="primary" :loading="loading">{{ t('common.search') }}</el-button>
    </form>
    <p v-else class="muted">{{ t('wave.queueHint') }}</p>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :data="rows" row-key="id" :empty-text="emptyText" data-card-below="780">
      <el-table-column v-for="(label,key) in columns" :key="key" :label="t(label!)" min-width="125">
        <template #default="{row}">{{ display(key,row) }}</template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <template #footer><el-button :icon="Close" @click="emit('close')">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
