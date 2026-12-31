<script setup lang="ts">
import { Alert as TAlert, Button as TButton, DatePicker as TDatePicker, Form as TForm, FormItem as TFormItem, Textarea as TTextarea, MessagePlugin } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed, ref } from 'vue'
import { CheckIcon as Check, CloseIcon as Close, AddIcon as Plus } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import PagedRecords from '../../../components/PagedRecords.vue'
import RowStatusSwitch from '../../../components/RowStatusSwitch.vue'
import TableActionIcon from '../../../components/TableActionIcon.vue'
import SysDict from '../../../components/SysDict.vue'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { OaDelegate, OaDelegateInput } from '../../../types/v1.generated'
import { displayError, request } from '../../../utils/apiClient'
import { initialStatus, useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { useOaOptions } from '../composables/useOaOptions'
import OaPicker from './OaPicker.vue'
import { fieldFeedback, validId } from '../model/formModel'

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
    MessagePlugin.success(t('common.saved'))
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
      <t-button theme="primary" :disabled="busy" @click="open()"><template #icon><Plus /></template>{{ t('common.add') }}</t-button>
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
    <t-form label-align="top" :disabled="pending" @submit="save">
      <p>{{ t('oa.coverHint') }}</p>
      <t-form-item required-mark :label="t('oa.agent')" v-bind="fieldFeedback(submitted && !draft.agentId ? t('form.requiredLabel') : '')">
        <OaPicker kind="APPROVER" :model-value="draft.agentId" :label="t('oa.agent')" :exclude="self ? [self] : []"
          @update:model-value="draft.agentId = typeof $event === 'string' ? $event : undefined" />
      </t-form-item>
      <t-form-item v-for="name in (['startsAt','endsAt'] as const)" :key="name" required-mark :label="t('oa.'+name)"
        v-bind="fieldFeedback(submitted && !draft[name] ? t('form.requiredLabel') : '')">
        <t-date-picker v-native-field :popup-props="{ overlayClassName: 'form-date-options' }" v-model="draft[name]" enable-time-picker value-type="Date" :aria-label="t('oa.'+name)" style="width:100%" />
      </t-form-item>
      <t-form-item required-mark :label="t('common.status')" v-bind="fieldFeedback(submitted && !draft.status ? t('form.requiredLabel') : '')">
        <SysDict :disabled="pending" v-model="draft.status" mode="radio" code="common_status" numeric />
      </t-form-item>
      <t-form-item :label="t('oa.remark')"><t-textarea v-native-field :model-value="draft.remark ?? undefined" @update:model-value="draft.remark=$event" :maxlength="500" /></t-form-item>
      <Transition name="form-feedback"><t-alert v-if="issue" theme="error" :title="issue" /></Transition>
    </t-form>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="pending" @click="close"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :loading="pending" @click="save"><template #icon><Check /></template>{{ t('common.save') }}</t-button>
    </template>
  </PageDialog>
</template>
