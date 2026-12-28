<script setup lang="ts">
import { computed, ref } from 'vue'
import { ElAlert, ElButton, ElDatePicker, ElForm, ElFormItem, ElInput, ElMessage } from 'element-plus'
import { Check, Close, Plus } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import PagedRecords from '../../components/PagedRecords.vue'
import RowStatusSwitch from '../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import SysDict from '../../components/SysDict.vue'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import { useRecordAction } from '../../hooks/useRecordAction'
import type { OaDelegate, OaDelegateInput } from '../../types/v1.generated'
import { displayError, request } from '../../utils/apiClient'
import { initialStatus, useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { useOaOptions } from './options'
import OaPicker from './OaPicker.vue'
import { validId } from './formModel'

const session = useSessionStore()
const { data: candidates } = useOaOptions(() => 'APPROVER')
const label = (id:string) => candidates.value?.find(option => option.value === id)?.label ?? '—'
const { busy, confirmUpdate, toggleStatus } = useRecordAction()
const list = ref<InstanceType<typeof PagedRecords>>()
const reload = async () => list.value?.load()
const path = '/oa/delegates'
const draft = ref<OaDelegate>()
const original = ref('')
const pending = ref(false)
const saveError = ref('')
const submitted = ref(false)
const self = computed(() => session.current?.userId)
const validation = computed(() => draft.value && validate(draft.value))
const issue = computed(() => (submitted.value && validation.value?.error) || saveError.value)
const canClose = useUnsavedForm(() => !!draft.value && JSON.stringify(draft.value) !== original.value, () => pending.value)

function open(row?:OaDelegate) {
  draft.value = row ? { ...row } : { status:initialStatus(session.dicts.common_status) }
  submitted.value = false
  saveError.value = ''
  original.value = JSON.stringify(draft.value)
}
async function close() {
  if (await canClose()) draft.value = undefined
}
function validate(row:OaDelegate) {
  const {agentId, startsAt, endsAt, status, remark, version} = row
  if (!validId(agentId) || agentId === self.value || !startsAt || !endsAt || !status || (row.id && version == null)) {
    return { error:t('error.OA_DELEGATE_INVALID') }
  }
  const start = new Date(startsAt), end = new Date(endsAt)
  if (!(end > start)) return { error:t('oa.deadline') }
  return { body:{ agentId, startsAt:start.toISOString(), endsAt:end.toISOString(), status, remark, version } satisfies OaDelegateInput }
}
async function save() {
  if (!draft.value || pending.value || !session.allowed('oa.delegate.manage')) return
  submitted.value = true
  saveError.value = ''
  const body = validation.value?.body
  if (!body) return
  pending.value = true
  try {
    const row = draft.value
    await request(row.id ? path+'/'+row.id : path, { method:row.id?'PUT':'POST', body })
    draft.value = undefined
    ElMessage.success(t('common.saved'))
    await reload()
  } catch (e) { saveError.value = displayError(e as Error) }
  finally { pending.value = false }
}
function remove(row:OaDelegate) {
  return confirmUpdate(t('common.deleteNamed',{name:t('oa.delegation')}),
    () => request(path+'/'+row.id,{ method:'DELETE', query:{ version:row.version } }), reload)
}
function toggle(row:OaDelegate, next:boolean) {
  return toggleStatus(t('oa.delegation'), next, () => {
    const { body, error } = validate({...row,status:next ? 1 : 2})
    if (!body) throw new Error(error)
    return request(path+'/'+row.id, { method:'PUT', body })
  }, reload)
}
</script>
<template>
  <PagedRecords ref="list" :path="path" title="menu.oa.tasks" hide-keyword :actions-width="108"
    :labels="{agentId:'oa.agent',startsAt:'oa.startsAt',endsAt:'oa.endsAt',status:'common.status',remark:'oa.remark'}">
    <template #tabs><slot name="tabs" /></template>
    <template #toolbar-actions>
      <el-button type="primary" :icon="Plus" :disabled="busy" @click="open()">{{ t('common.add') }}</el-button>
    </template>
    <template #filters="{filters}">
      <SysDict v-model="filters.status" clearable numeric mode="select" code="common_status" :placeholder="t('common.status')" :aria-label="t('common.status')" />
    </template>
    <template #agentId="{row}">{{ label(row.agentId) }}</template>
    <template #status="{row}">
      <RowStatusSwitch :value="row.status" :name="label(row.agentId)" :writable="session.allowed('oa.delegate.manage')"
        :disabled="busy" :toggle="next=>toggle(row,next)" />
    </template>
    <template #actions="{row}">
      <TableActionIcon action="edit" :label="t('common.edit')" :disabled="busy" @click="open(row)" />
      <TableActionIcon action="delete" :label="t('common.delete')" :disabled="busy" @click="remove(row)" />
    </template>
  </PagedRecords>
  <PageDialog v-if="draft" :model-value="true" :before-close="close" width="min(500px,95vw)" :title="t('oa.delegation')">
    <el-form label-position="top" :disabled="pending" @submit.prevent="save">
      <p>{{ t('oa.coverHint') }}</p>
      <el-form-item required :label="t('oa.agent')" :error="submitted && !draft.agentId ? t('form.requiredLabel') : ''">
        <OaPicker kind="APPROVER" :model-value="draft.agentId" :label="t('oa.agent')" :exclude="self ? [self] : []"
          @update:model-value="draft.agentId = typeof $event === 'string' ? $event : undefined" />
      </el-form-item>
      <el-form-item v-for="name in (['startsAt','endsAt'] as const)" :key="name" required :label="t('oa.'+name)"
        :error="submitted && !draft[name] ? t('form.requiredLabel') : ''">
        <el-date-picker v-model="draft[name]" type="datetime" :aria-label="t('oa.'+name)" style="width:100%" />
      </el-form-item>
      <el-form-item required :label="t('common.status')" :error="submitted && !draft.status ? t('form.requiredLabel') : ''">
        <SysDict v-model="draft.status" mode="radio" code="common_status" numeric />
      </el-form-item>
      <el-form-item :label="t('oa.remark')"><el-input type="textarea" v-model="draft.remark" maxlength="500" /></el-form-item>
      <Transition name="form-feedback"><el-alert v-if="issue" type="error" :title="issue" :closable="false" /></Transition>
    </el-form>
    <template #footer>
      <el-button :icon="Close" :disabled="pending" @click="close">{{ t('common.cancel') }}</el-button>
      <el-button type="primary" :icon="Check" :loading="pending" @click="save">{{ t('common.save') }}</el-button>
    </template>
  </PageDialog>
</template>
