<script setup lang="ts">
import { Button as TButton, Tag as TTag } from 'tdesign-vue-next'
import { sessionClientLabels, sessionClientWidths } from '../../operations/model/logPresentation'
import ClientValue from '../../operations/components/ClientValue.vue'
import SessionIp from '../../operations/components/SessionIp.vue'
import { CloseIcon as Close, RefreshIcon as Refresh, SearchIcon as Search } from 'tdesign-icons-vue-next'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { onMounted, ref } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { useLocalPagination } from '../../../hooks/useLocalPagination'
import ClearableInput from '../../../components/ClearableInput.vue'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request, type Row } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import type { OnlineUser } from '../../../types/v1.generated'

const props = defineProps<{ employee?:Row; orgId?:string; keyword?:string }>()
const emit = defineEmits<{ close:[]; changed:[] }>()
const session = useSessionStore()
const keyword = ref(props.keyword ?? '')
const { busy,perform } = useRecordAction()
const { rows, total, page, size, error, loading, load, retry, changeSize } = usePaginatedQuery<OnlineUser>(
  () => '/users/sessions', () => ({ keyword:keyword.value,orgId:props.orgId }),undefined,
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
  <PageDialog :model-value="true" :title="employee ? t('accounts.sessionsFor',{name:employee.account}) : t('accounts.sessions')"
    width="min(760px,94vw)" :before-close="done => !busy && done()" @close="emit('close')">
    <form class="toolbar" @submit.prevent="load(1)">
      <ClearableInput v-if="!employee" v-model="keyword" :placeholder="t('space.search')" :aria-label="t('space.search')" />
      <t-button theme="primary" type="submit" :loading="loading" :disabled="busy"><template #icon><component :is="employee ? Refresh : Search" /></template>{{ t(employee ? 'common.refresh' : 'common.search') }}</t-button>
    </form>
    <ListQueryError :error="error" retryable @retry="retry" />
    <AdaptiveTable :data="employee ? visible : rows" row-key="sid" data-card-below="700">
      <RecordColumn col-key="account" :title="t('audit.userEntity')" min-width="188" :ellipsis="false">
        <template #default="{row}">
          <div class="session-account">
            <span>{{ row.account }}</span>
            <t-tag variant="light-outline" theme="primary" v-if="row.isCurrent === true">{{ t('operations.onlineUsers.current') }}</t-tag>
          </div>
        </template>
      </RecordColumn>
      <RecordColumn :title="t('operations.onlineUsers.issuedAt')"><template #default="{row}">{{ dateTime(row.loginAt) }}</template></RecordColumn>
      <RecordColumn :title="t('space.expireTime')"><template #default="{row}">{{ dateTime(row.expiresAt) }}</template></RecordColumn>
      <RecordColumn v-for="(label, field) in sessionClientLabels" :key="field" :col-key="field" :title="t(label)"
        :min-width="sessionClientWidths[field]" :ellipsis="field !== 'ip'">
        <template #default="{row}">
          <SessionIp v-if="field === 'ip'" :client="row" />
          <ClientValue v-else :client="row" :field="field" />
        </template>
      </RecordColumn>
      <RecordColumn width="78" fixed="right" class-name="operation-column" :ellipsis="false" :title="t('common.actions')"><template #default="{row}">
        <TableActionIcon action="end" :label="t('operations.onlineUsers.end')" v-if="canEnd(row)" :disabled="busy || loading" @click="end(row)" />
      </template></RecordColumn>
    </AdaptiveTable>
    <ListPagination v-if="employee" jumper v-bind="pagination" />
    <ListPagination v-else :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <template #footer><t-button theme="default" variant="outline" :disabled="busy" @click="emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
<style scoped>
.session-account { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; }
.session-account > span:first-child { min-width: 0; white-space: normal; overflow-wrap: anywhere; }
</style>
