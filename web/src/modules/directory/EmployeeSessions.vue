<script setup lang="ts">
import { clientLabels, clientWidths } from '../operations/logPresentation'
import ClientValue from '../operations/ClientValue.vue'
import { Close, Refresh, Search } from '@element-plus/icons-vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { onMounted, ref } from 'vue'
import { ElButton, ElTableColumn, ElTag } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ClearableInput from '../../components/ClearableInput.vue'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { useRecordAction } from '../../hooks/useRecordAction'
import { request, type Row } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import type { OnlineUser } from '../../types/v1.generated'

const props = defineProps<{ employee?:Row; orgId?:string; keyword?:string }>()
const emit = defineEmits<{ close:[]; changed:[] }>()
const session = useSessionStore()
const keyword = ref(props.keyword ?? '')
const { busy,perform } = useRecordAction()
const { rows, total, page, size, error, loading, load, retry, changeSize } = usePaginatedQuery<OnlineUser>(
  null, () => '/users/sessions', () => ({ keyword:keyword.value,orgId:props.orgId }),undefined,
  props.employee ? {readTree:()=>request<OnlineUser[]>('/users/'+props.employee!.id+'/sessions')} : undefined)
const canEnd = (item:OnlineUser) => item.sid && !item.isCurrent && (props.employee?.id ?? item.userId) !== session.current?.userId
function end(item:OnlineUser) {
  const id = props.employee?.id ?? item.userId
  if (!id || !canEnd(item)) return
  void perform(async () => {
    await request('/users/'+id+'/sessions/'+encodeURIComponent(item.sid!),{method:'DELETE'})
    await load()
    emit('changed')
  },t('operations.onlineUsers.confirm',{name:props.employee?.account ?? item.account,time:dateTime(item.loginAt)}))
}
onMounted(()=>load())
const { visible, pagination } = useLocalPagination(() => rows.value)
</script>
<template>
  <PageDialog :model-value="true" append-to-body :title="employee ? t('accounts.sessionsFor',{name:employee.account}) : t('accounts.sessions')"
    width="min(760px,94vw)" :before-close="done => !busy && done()" @close="emit('close')">
    <form class="inline-actions" @submit.prevent="load(1)">
      <ClearableInput v-if="!employee" v-model="keyword" :placeholder="t('space.search')" :aria-label="t('space.search')" />
      <el-button :icon="employee ? Refresh : Search" native-type="submit" :loading="loading" :disabled="busy">{{ t(employee ? 'common.refresh' : 'common.search') }}</el-button>
    </form>
    <ListQueryError :error="error" retryable @retry="retry" />
    <AdaptiveTable :data="employee ? visible : rows" row-key="sid" data-card-below="700">
      <el-table-column prop="account" :label="t('identity.login.username')" min-width="166">
        <template #default="{row}">
          <div class="session-account">
            <span>{{ row.account }}</span>
            <el-tag v-if="row.isCurrent === true" size="small">{{ t('operations.onlineUsers.current') }}</el-tag>
          </div>
        </template>
      </el-table-column>
      <el-table-column :label="t('operations.onlineUsers.issuedAt')"><template #default="{row}">{{ dateTime(row.loginAt) }}</template></el-table-column>
      <el-table-column :label="t('space.expireTime')"><template #default="{row}">{{ dateTime(row.expiresAt) }}</template></el-table-column>
      <el-table-column v-for="(label, field) in clientLabels" :key="field" :label="t(label)" :min-width="clientWidths[field]" show-overflow-tooltip>
        <template #default="{row}"><ClientValue :client="row" :field="field" /></template>
      </el-table-column>
      <el-table-column width="78" fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')"><template #default="{row}">
        <TableActionIcon action="end" :label="t('operations.onlineUsers.end')" v-if="canEnd(row)" :disabled="busy || loading" @click="end(row)" />
      </template></el-table-column>
    </AdaptiveTable>
    <ListPagination v-if="employee" jumper v-bind="pagination" />
    <ListPagination v-else :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <template #footer><el-button :icon="Close" :disabled="busy" @click="emit('close')">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
<style scoped>
.session-account { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; }
.session-account > span:first-child { min-width: 0; white-space: normal; overflow-wrap: anywhere; }
</style>
