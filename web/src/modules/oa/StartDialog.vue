<script setup lang="ts">
import { computed, ref, shallowRef } from 'vue'
import { ElAlert, ElButton, ElForm, ElFormItem, ElInput, ElMessage } from 'element-plus'
import { Close, Promotion } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import ListQueryError from '../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import { request, displayError } from '../../utils/apiClient'
import type { OaStartForm, OaInstanceDetail, OaStartInput, OaPreviewInput } from '../../types/v1.generated'
import { useActivity, useSnapshot } from '../collaboration/activity'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { copyForStart, prepareForm, required, type Selections, type Values } from './formModel'
import ApprovalFields from './ApprovalFields.vue'
import RoutePreview from './RoutePreview.vue'
import { bindingModes, validBusinessKey } from './policies'

const props = defineProps<{ definitionId: string; previous?: OaInstanceDetail }>()
const emit = defineEmits<{ close: []; saved: [] }>()
const session = useSessionStore()
const activity = useActivity()
const { data, load, loading, error } = useSnapshot<OaStartForm>('/oa/definitions/' + props.definitionId + '/start-form')
const form = shallowRef<OaStartForm>()
const title = ref('')
const businessKey = ref('')
const custom = computed(()=>form.value?.version?.bindingMode==='CUSTOM_ROUTE')
const values = ref<Values>({})
const selections = ref<Selections>({})
const pending = ref(false)
const issue = ref('')
const submitted = ref(false)
const snapshot = computed(() => JSON.stringify([title.value, businessKey.value, values.value, selections.value]))
const input = computed<OaPreviewInput|undefined>(() => {
  const version = form.value?.version
  if (!session.inOriginTenant || !form.value || !version?.versionNo || custom.value && !validBusinessKey(businessKey.value)) return
  const payload = prepareForm(form.value, values.value, selections.value)
  if (!payload.valid) return
  return {processVersion:version.versionNo, data:custom.value ? {} : payload.data, selections:payload.selections,
    ...(custom.value && {businessType:version.businessType, businessKey:businessKey.value})}
})
const original = ref(snapshot.value)
const canClose = useUnsavedForm(() => snapshot.value !== original.value, () => pending.value)
async function close() {
  if (await canClose()) emit('close')
}
async function open() {
  if (!session.inOriginTenant) return
  issue.value = ''
  if (!await load() || !data.value) return
  try {
    const draft = data.value
    if (draft.version?.definitionId !== props.definitionId || !draft.version.versionNo) throw new Error(t('error.OA_DEFINITION_UNAVAILABLE'))
    if (!bindingModes.some(mode=>mode===draft.version?.bindingMode)) throw new Error(t('error.OA_BINDING_INVALID'))
    values.value = copyForStart(draft, props.previous?.data ?? {})
    if (draft.version.bindingMode==='CUSTOM_ROUTE' && props.previous?.instance?.businessType===draft.version.businessType)
      businessKey.value=props.previous?.instance?.businessKey ?? ''
    title.value = props.previous?.instance?.title ?? ''
    form.value = draft
    original.value = snapshot.value
  } catch (e) { issue.value = displayError(e as Error) }
}
async function send() {
  const version = form.value?.version
  if (!session.inOriginTenant || pending.value || !form.value || !version?.versionNo) return
  submitted.value = true
  if (!title.value.trim() || !input.value) return
  pending.value = true
  issue.value = ''
  try {
    await request('/oa/instances', { method:'POST', body: {
      definitionId:props.definitionId, title:title.value.trim(), ...input.value,
    } satisfies OaStartInput })
    original.value = snapshot.value
    activity.changed()
    ElMessage.success(t('oa.submitted'))
    emit('saved')
  } catch (e) { issue.value = displayError(e as Error) }
  finally { pending.value = false }
}
void open()
</script>
<template>
  <PageDialog :model-value="true" :title="form?.version?.name || t('oa.start')" width="min(760px, 95vw)"
    append-to-body :before-close="close">
    <el-alert v-if="!session.inOriginTenant" type="warning" show-icon :closable="false" :title="t('oa.localAccountRequired')" />
    <p v-else-if="loading">{{ t('common.loading') }}</p>
    <ListQueryError v-else-if="!form" :error="error || issue" retryable @retry="open" />
    <el-form v-else label-position="top" :disabled="pending" @submit.prevent="send">
      <el-form-item required :label="t('oa.title')" :error="submitted && !title.trim() ? required(t('oa.title')) : ''">
        <el-input v-model="title" maxlength="160" :aria-label="t('oa.title')" />
      </el-form-item>
      <el-form-item v-if="custom" required :label="t('oa.businessKey')"
        :error="submitted && !validBusinessKey(businessKey) ? t('error.OA_BINDING_INVALID') : ''">
        <el-input v-model.trim="businessKey" maxlength="128" :aria-label="t('oa.businessKey')" />
        <small>{{ t('oa.businessType') }} · {{ form.version?.businessType }}</small>
      </el-form-item>
      <ApprovalFields :form="form" :values="values" :selections="selections" :submitted="submitted" :disabled="pending" :custom="custom" />
      <RoutePreview :id="definitionId" :input="input" />
      <Transition name="form-feedback"><el-alert v-if="issue" type="error" :title="issue" :closable="false" /></Transition>
    </el-form>
    <template #footer>
      <el-button :icon="Close" :disabled="pending" @click="close">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Promotion" type="primary" :disabled="!session.inOriginTenant || !form" :loading="pending" @click="send">{{ t('oa.submit') }}</el-button>
    </template>
  </PageDialog>
</template>
