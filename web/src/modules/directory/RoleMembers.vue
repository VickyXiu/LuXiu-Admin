<script setup lang="ts">
import { CircleClose, Close, Plus, Search, Setting, User } from '@element-plus/icons-vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { computed, onMounted, ref } from 'vue'
import { ElButton, ElMessage, ElOption, ElTableColumn, ElLoadingDirective as vLoading } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { flatten } from './resources'
import AdaptiveTable from '../../components/AdaptiveTable'
import ClearableInput from '../../components/ClearableInput.vue'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { request, type Row } from '../../utils/apiClient'
import { t } from '../localization/messages'
import { useSessionStore } from '../identity/stores/sessionStore'
import { useRequestError } from '../../hooks/useRequestError'

const showRequestError = useRequestError()

const props = defineProps<{ role:Row }>()
const emit = defineEmits<{ close:[]; changed:[] }>()
const session = useSessionStore()
const manage = session.allowed('role.manage')
const path = '/roles/' + props.role.id
const adding = ref(false)
const keyword = ref('')
const orgId = ref<string>()
const orgs = ref<Row[]>([])
const selected = ref<Row[]>([])
const { busy, perform } = useRecordAction()
const { rows, total, page, size, load, changeSize, loading, error, retry, retryable, emptyText } =
  usePaginatedQuery(null, () => path + (adding.value ? '/candidate-users' : '/users'), () => ({ keyword:keyword.value, orgId:orgId.value }))
const selectable = (row:Row) => manage && row.id !== session.current?.userId && !row.currentUser && row.accountType === 777
const canChange = computed(() => !busy.value && !loading.value && !error.value)
async function switchList(add:boolean) {
  adding.value = add
  selected.value = []
  keyword.value = ''
  orgId.value = undefined
  if (add && !orgs.value.length) {
    void request<Row[]>('/orgs/tree').then(tree => { orgs.value = flatten(tree) })
      .catch(showRequestError)
  }
  await load(1)
}
function update(items:Row[]) {
  if (!canChange.value || !items.length || items.length > 100 || !items.every(selectable)) return
  const userIds = items.map(row => row.id)
  const add = adding.value
  void perform(async () => {
    const result = await request(path + '/users', { method:add ? 'POST' : 'DELETE', body:{ userIds } })
    ElMessage.success(t(add ? 'roles.users.granted' : 'roles.users.revoked', { count:result.updatedCount }))
    emit('changed')
    if (add) await switchList(false)
    else await load()
  }, add ? undefined : t('roles.users.confirmRevoke', { count:userIds.length, role:props.role.name }))
}
onMounted(() => load())
</script>
<template>
  <PageDialog :model-value="true" :title="role.name + ' · ' + t(adding ? 'roles.users.add' : 'roles.users.assigned')"
    width="min(880px,94vw)" :before-close="done => !busy && done()" @close="emit('close')">
    <form class="toolbar" @submit.prevent="load(1)">
      <ClearableInput v-model="keyword" :placeholder="t('space.search')" :aria-label="t('space.search')" />
      <AdaptiveSelect v-if="adding && orgs.length" v-model="orgId" filterable clearable :aria-label="t('imports.departments')" :placeholder="t('imports.departments')">
        <el-option v-for="org in orgs" :key="org.id" :label="org.name" :value="org.id" />
      </AdaptiveSelect>
      <el-button :icon="Search" native-type="submit" :disabled="busy">{{ t('common.search') }}</el-button>
      <el-button :icon="adding ? User : Plus" v-if="manage" type="primary" :disabled="busy" @click="switchList(!adding)">{{ t(adding ? 'roles.users.assigned' : 'roles.users.add') }}</el-button>
    </form>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :key="String(adding)" v-loading="loading" :data="rows" :empty-text="emptyText" row-key="id" @selection-change="selected = $event">
      <el-table-column v-if="manage" type="selection" :selectable="selectable" width="46" />
      <el-table-column prop="account" :label="t('identity.login.username')" />
      <el-table-column prop="realName" :label="t('space.realName')" />
      <el-table-column prop="orgName" :label="t('imports.departments')" />
      <el-table-column v-if="manage && !adding" fixed="right" class-name="operation-column" :show-overflow-tooltip="false" width="78" :label="t('common.actions')">
        <template #default="{row}"><TableActionIcon action="revoke" :label="t('roles.users.revoke')" :disabled="!canChange || !selectable(row)" @click="update([row])" /></template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination :disabled="busy" :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="emit('close')">{{ t('common.close') }}</el-button>
      <el-button :icon="adding ? Setting : CircleClose" v-if="manage" :type="adding ? 'primary' : 'danger'" :disabled="!selected.length || selected.length > 100 || !canChange" @click="update(selected)">
        {{ t(adding ? 'common.grant' : 'roles.users.revokeMany') }} ({{ selected.length }})
      </el-button>
    </template>
  </PageDialog>
</template>
