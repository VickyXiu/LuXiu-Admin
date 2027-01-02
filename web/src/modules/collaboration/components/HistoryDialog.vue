<script setup lang="ts">
import BooleanTag from '../../../components/BooleanTag.vue'
import { Button as TButton, Input as TInput, Option as TOption } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { CloseIcon as Close, SearchIcon as Search } from 'tdesign-icons-vue-next'
import { onMounted, reactive, ref } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { booleanOptions, t } from '../../configuration/composables/messageStore'
import { dateTime, relationName } from '../../../utils/displayFormatters'
import type { ExpiryDelivery, LockHistory } from '../../../types/v1.generated'
import type { Row } from '../../../utils/apiClient'

const session = useSessionStore()
const props = defineProps<{ locks?:boolean }>()
const emit = defineEmits<{close:[]}>()
const filters = reactive({keyword:'',locked:undefined as boolean|undefined})
const applied = ref<Row>({})
const columns = props.locks
  ? {account:'audit.userEntity',locked:'common.status',reason:'common.reason',createdAt:'wave.lockTime',lockedUntil:'wave.end',unlockedAt:'wave.releaseTime',updatedByName:'wave.operator'}
  : {tenantName:'space.tenant',days:'wave.daysBefore',deadline:'wave.deadline',channel:'wave.channel',queuedAt:'wave.queue'}
const { rows, total, page, size, changeSize, load, emptyText, error, retry, retryable, loading } = usePaginatedQuery<ExpiryDelivery | LockHistory>(
    () => props.locks ? '/users/lock-history' : '/expiry-reminders/deliveries', () => applied.value)
onMounted(() => load())
function search() {
  applied.value = {...filters}
  void load(1)
}
function display(key:string,row:Row) {
  const value = row[key]
  if (key === 'locked') return typeof value === 'boolean' ? t(value ? 'wave.locked' : 'wave.released') : '—'
  if (key === 'channel') return session.dicts.expiry_channel?.find(item=>item.value === value)?.label?.trim() || t('wave.'+value,{},'—')
  if (key === 'tenantName') return relationName(row.tenantId, value) || '—'
  if (key === 'account' || key === 'updatedByName') return relationName(key === 'account' ? row.userId : row.updatedBy, value) || '—'
  if (['createdAt','lockedUntil','unlockedAt','deadline','queuedAt'].includes(key)) return value ? dateTime(value) : '—'
  return value ?? '—'
}
</script>
<template>
  <PageDialog :model-value="true" :title="t(locks ? 'wave.lockHistory':'wave.deliveries')" width="min(1100px,94vw)" @close="emit('close')">
    <form v-if="locks" class="toolbar" @submit.prevent="search">
      <t-input v-native-field v-model="filters.keyword" clearable :placeholder="t('space.search')" />
      <AdaptiveSelect v-model="filters.locked" clearable :value-on-clear="undefined" :placeholder="t('common.status')">
        <t-option v-for="item in booleanOptions(session.dicts.lock_state)" :key="String(item.value)" v-bind="item" />
      </AdaptiveSelect>
      <t-button theme="primary" type="submit" :loading="loading"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
    </form>
    <p v-else class="muted">{{ t('wave.queueHint') }}</p>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :loading="loading" :data="rows" row-key="id" :empty-text="emptyText" data-card-below="780">
      <RecordColumn v-for="(label,key) in columns" :key="key" :title="t(label!)" min-width="125">
        <template #default="{row}">
          <BooleanTag v-if="key === 'locked'" :value="row.locked" warning>{{ display(key,row) }}</BooleanTag>
          <template v-else>{{ display(key,row) }}</template>
        </template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <template #footer><t-button theme="default" variant="outline" @click="emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
