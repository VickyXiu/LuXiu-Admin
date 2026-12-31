<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { DesktopIcon as Monitor, PoweroffIcon as SwitchButton, UserIcon as User } from 'tdesign-icons-vue-next'
import { computed, onMounted, ref } from 'vue'
import DynamicFormDialog, { type FormField } from '../../../components/DynamicFormDialog.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request, type Row } from '../../../utils/apiClient'
import EmployeeSessions from './EmployeeSessions.vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import AccountAvatar from '../../../components/AccountAvatar.vue'
import { employeeAvatar } from '../model/resources'
import ProfileAvatar from '../../tenancy/components/ProfileAvatar.vue'
import { t } from '../../configuration/composables/messageStore'
import type { RoleAssignment } from '../../../types/v1.generated'

const props = defineProps<{ row:Row; assignOnly?:boolean }>()
const emit = defineEmits<{ changed:[]; close:[] }>()
const session = useSessionStore()
const { busy,perform } = useRecordAction()
const platform = session.isSystem
const path = '/users/' + props.row.id
const self = session.current?.userId === props.row.id
const manager = !self && session.allowed('user.manage')
const canAssign = !self && (manager || session.allowed('user.assign'))
const canAdmin = manager && !platform && (session.current?.isSuperAdmin || session.current?.accountType === 888)
const staff = props.row.accountType === 777
const admin = props.row.accountType === 888
const sessions = computed(() => session.allowed('user.sessions') &&
  (session.current?.sessionAdmin === 'BOTH' || session.current?.sessionAdmin === 'ALL'))
const individual = computed(() => session.current?.sessionAdmin === 'BOTH')
const terminals = ref(false)
const fields = ref<FormField[]>([])
const draft = ref<Row>({})
const editing = ref(false)
const url = computed(() => employeeAvatar(props.row,session.allowed('user.view')))
const assignmentTitle = computed(() => t(canAdmin ? 'wave.assigned' : 'space.roleIds'))
function close() {
  editing.value = false
  if (props.assignOnly) emit('close')
}
onMounted(() => { if (props.assignOnly) void assign().then(() => { if (!editing.value) close() }) })
async function assign() {
  if (!canAssign || !(staff || (admin && canAdmin))) return
  await perform(async () => {
    const roles = await request<Row[]>('/roles/options')
    fields.value = [{key:'roleIds',label:t('space.roleIds'),kind:'select',multiple:true,
      options:roles.map(role => ({value:role.id,label:role.name}))}]
    if (canAdmin) fields.value.push({key:'isAdmin',label:t('wave.admin'),kind:'switch',help:t('wave.adminHint')})
    draft.value = {roleIds:[...(props.row.roleIds ?? [])],isAdmin:admin}
    editing.value = true
  })
}
function save() {
  void perform(async () => {
    const body:RoleAssignment = { roleIds:draft.value.roleIds ?? [],version:props.row.version }
    if (canAdmin && admin !== draft.value.isAdmin) body.isAdmin = draft.value.isAdmin
    await request(path + '/roles',{method:'PUT',body})
    close()
    emit('changed')
  })
}
function endAll() {
  if (self || !sessions.value) return
  void perform(async () => {
    await request(path + '/sessions',{method:'DELETE'})
    terminals.value = false
    emit('changed')
  },t('wave.endAllConfirm',{name:props.row.account}))
}
</script>
<template>
  <template v-if="!assignOnly">
    <AccountAvatar v-if="!manager || !staff" class="employee-avatar" :name="row.realName || row.account" :url="url" unified />
    <ProfileAvatar v-if="manager && staff" :user-id="row.id" :name="row.realName || row.account" :url="url" :disabled="busy || !manager || !staff" @saved="emit('changed')" />
    <div class="heading-actions">
      <strong v-if="admin">{{ t('wave.admin') }}</strong>
      <t-button theme="default" variant="outline" v-if="canAssign && (staff || (admin && canAdmin))" :disabled="busy" @click="assign"><template #icon><User /></template>{{ assignmentTitle }}</t-button>
      <t-button theme="default" variant="outline" v-if="sessions && individual" :disabled="busy" @click="terminals=true"><template #icon><Monitor /></template>{{ t('accounts.sessions') }}</t-button>
      <t-button theme="default" variant="outline" v-if="sessions && !self" :disabled="busy" @click="endAll"><template #icon><SwitchButton /></template>{{ t('wave.endAll') }}</t-button>
    </div>
    <EmployeeSessions v-if="terminals && sessions && individual" :employee="row" @close="terminals=false" @changed="emit('changed')" />
  </template>
  <DynamicFormDialog v-if="editing" v-model="draft" open :title="assignmentTitle + ' · ' + row.account" :fields="fields"
    :pending="busy" @close="close" @submit="save" />
</template>
