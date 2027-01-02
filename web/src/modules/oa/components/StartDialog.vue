<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Alert as TAlert, Button as TButton, FormItem as TFormItem, Input as TInput, MessagePlugin } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed, ref, shallowRef } from 'vue'
import { CloseIcon as Close, SendIcon as Promotion } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { request, displayError } from '../../../utils/apiClient'
import type { OaStartForm, OaInstanceDetail, OaStartInput, OaPreviewInput } from '../../../types/v1.generated'
import { useActivity, useSnapshot } from '../../collaboration/composables/useActivity'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { fieldFeedback, copyForStart, prepareForm, required, type Selections, type Values } from '../model/formModel'
import ApprovalFields from './ApprovalFields.vue'
import RoutePreview from './RoutePreview.vue'
import { bindingModes, validBusinessKey } from '../model/policies'

const props = defineProps<{ definitionId: string; previous?: OaInstanceDetail }>()
const emit = defineEmits<{ close: []; saved: [] }>()
const session = useSessionStore()
const activity = useActivity()
const { data, load, error } = useSnapshot<OaStartForm>('/oa/definitions/' + props.definitionId + '/start-form')
const form = shallowRef<OaStartForm>()
const title = ref('')
const businessKey = ref('')
const custom = computed(()=>form.value?.version?.bindingMode==='CUSTOM_ROUTE')
const values = ref<Values>({})
const selections = ref<Selections>({})
const pending = ref(false)
const preparing = ref(false)
const issue = ref('')
const submitted = ref(false)
const editor = ref<InstanceType<typeof ApprovalFields>>()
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
  preparing.value = true
  try {
    if (!await load()) {
      if (!error.value) issue.value = t('client.failed')
      return
    }
    const draft = data.value
    if (draft?.version?.definitionId !== props.definitionId || !draft.version.versionNo) throw new Error(t('error.OA_DEFINITION_UNAVAILABLE'))
    if (!bindingModes.some(mode=>mode===draft.version?.bindingMode)) throw new Error(t('error.OA_BINDING_INVALID'))
    values.value = copyForStart(draft, props.previous?.data ?? {})
    if (draft.version.bindingMode==='CUSTOM_ROUTE' && props.previous?.instance?.businessType===draft.version.businessType)
      businessKey.value=props.previous?.instance?.businessKey ?? ''
    title.value = props.previous?.instance?.title ?? ''
    form.value = draft
    original.value = snapshot.value
  } catch (e) { issue.value = displayError(e as Error) || t('client.failed') }
  finally { preparing.value = false }
}
async function send() {
  const version = form.value?.version
  if (!session.inOriginTenant || pending.value || !form.value || !version?.versionNo) return
  submitted.value = true
  if (!await editor.value?.validate() || pending.value || !session.inOriginTenant || !title.value.trim() || !input.value) return
  pending.value = true
  issue.value = ''
  try {
    await request('/oa/instances', { method:'POST', body: {
      definitionId:props.definitionId, title:title.value.trim(), ...input.value,
    } satisfies OaStartInput })
    original.value = snapshot.value
    activity.changed()
    MessagePlugin.success(t('oa.submitted'))
    emit('saved')
  } catch (e) { issue.value = displayError(e as Error) }
  finally { pending.value = false }
}
void open()
</script>
<template>
  <PageDialog :preparing="preparing" :model-value="true" :title="readableOaName(form?.version?.id,form?.version?.name) || t('oa.start')" width="min(760px, 95vw)"
    :before-close="close">
    <t-alert v-if="!session.inOriginTenant" theme="warning" :title="t('oa.localAccountRequired')" />
    <ListQueryError v-else-if="!form" :error="error || issue" retryable @retry="open" />
    <ApprovalFields v-else ref="editor" :form="form" :values="values" :selections="selections"
      :disabled="pending" :custom="custom" @submit="send">
      <template #heading>
        <t-form-item required-mark :label="t('oa.title')" v-bind="fieldFeedback(submitted && !title.trim() ? required(t('oa.title')) : '')">
          <t-input v-native-field :disabled="pending" v-model="title" :maxlength="160" :aria-label="t('oa.title')" />
        </t-form-item>
        <t-form-item v-if="custom" required-mark :label="t('oa.businessKey')"
          v-bind="fieldFeedback(submitted && !validBusinessKey(businessKey) ? t('error.OA_BINDING_INVALID') : '')">
          <t-input v-native-field :disabled="pending" v-model.trim="businessKey" :maxlength="128" :aria-label="t('oa.businessKey')" />
        </t-form-item>
      </template>
      <template #footer>
        <RoutePreview :id="definitionId" :input="input" />
        <Transition name="form-feedback"><t-alert v-if="issue" theme="error" :title="issue" /></Transition>
      </template>
    </ApprovalFields>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="pending" @click="close"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :disabled="!session.inOriginTenant || !form" :loading="pending" @click="send"><template #icon><Promotion /></template>{{ t('oa.submit') }}</t-button>
    </template>
  </PageDialog>
</template>
