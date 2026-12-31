<script setup lang="ts">
import { Button as TButton, Option as TOption, MessagePlugin } from 'tdesign-vue-next'
import { CloseCircleIcon as CircleClose, CloseIcon as Close, AddIcon as Plus, SearchIcon as Search, SettingIcon as Setting, UserIcon as User } from 'tdesign-icons-vue-next'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import { computed, onMounted, ref } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { flatten } from '../model/resources'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ClearableInput from '../../../components/ClearableInput.vue'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import { request, type Row } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { useRequestError } from '../../../hooks/useRequestError'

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
  usePaginatedQuery(() => path + (adding.value ? '/candidate-users' : '/users'), () => ({ keyword:keyword.value, orgId:orgId.value }))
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
    MessagePlugin.success(t(add ? 'roles.users.granted' : 'roles.users.revoked', { count:result.updatedCount }))
    emit('changed')
    if (add) await switchList(false)
    else await load()
  }, add ? undefined : t('roles.users.confirmRevoke', { count:userIds.length, role:props.role.name }))
}
onMounted(() => load())
</script>
<template>
  <PageDialog :model-value="true" :title="(role.name?.trim() || '—') + ' · ' + t(adding ? 'roles.users.add' : 'roles.users.assigned')"
    width="min(880px,94vw)" :before-close="done => !busy && done()" @close="emit('close')">
    <form class="toolbar" @submit.prevent="load(1)">
      <ClearableInput v-model="keyword" :placeholder="t('space.search')" :aria-label="t('space.search')" />
      <AdaptiveSelect v-if="adding && orgs.length" v-model="orgId" filterable clearable :aria-label="t('imports.departments')" :placeholder="t('imports.departments')">
        <t-option v-for="org in orgs" :key="org.id" :label="org.name" :value="org.id" />
      </AdaptiveSelect>
      <t-button theme="default" variant="outline" type="submit" :disabled="busy"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
      <t-button theme="primary" v-if="manage" :disabled="busy" @click="switchList(!adding)"><template #icon><component :is="adding ? User : Plus" /></template>{{ t(adding ? 'roles.users.assigned' : 'roles.users.add') }}</t-button>
    </form>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <AdaptiveTable :key="String(adding)" :loading="loading" :data="rows" :empty-text="emptyText" row-key="id" @selection-change="selected = $event">
      <RecordColumn v-if="manage" type="multiple" :selectable="selectable" width="46" />
      <RecordColumn col-key="account" :title="t('identity.login.username')" />
      <RecordColumn col-key="realName" :title="t('space.realName')" />
      <RecordColumn col-key="orgName" :title="t('imports.departments')" />
      <RecordColumn v-if="manage && !adding" fixed="right" class-name="operation-column" :ellipsis="false" width="78" :title="t('common.actions')">
        <template #default="{row}"><TableActionIcon action="revoke" :label="t('roles.users.revoke')" :disabled="!canChange || !selectable(row)" @click="update([row])" /></template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination :disabled="busy" :total="total" :page="page" :size="size" @change="load" @size="changeSize" />
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="busy" @click="emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <t-button :theme="adding ? 'primary' : 'danger'" v-if="manage" :disabled="!selected.length || selected.length > 100 || !canChange" @click="update(selected)"><template #icon><component :is="adding ? Setting : CircleClose" /></template>
        {{ t(adding ? 'common.grant' : 'roles.users.revokeMany') }} ({{ selected.length }})
      </t-button>
    </template>
  </PageDialog>
</template>
