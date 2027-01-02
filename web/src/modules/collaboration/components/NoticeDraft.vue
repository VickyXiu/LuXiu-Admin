<script setup lang="ts">
import { relationName } from '../../../utils/displayFormatters'
import { Alert as TAlert, Button as TButton, Input as TInput, Option as TOption, MessagePlugin } from 'tdesign-vue-next'
import { revealInvalidField, vNativeField } from '../../../components/nativeField'
import { CheckIcon as Check, CloseIcon as Close, BrowseIcon as View } from 'tdesign-icons-vue-next'
import { computed, nextTick, onMounted, reactive, ref, useId, watch } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import SysDict from '../../../components/SysDict.vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import NoticeContent from './NoticeContent.vue'
import NoticeFiles from './NoticeFiles.vue'
import RichTextEditor from '../../../components/RichTextEditor.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { displayError, request } from '../../../utils/apiClient'
import { htmlToText, isRichText, sanitizeHtml } from '../../../utils/sanitizeHtml'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { useActivity, useSnapshot } from '../composables/useActivity'
import type { Draft, Audience, Notice } from '../model/collaboration'
import type { NoticeDefaults, NoticeInput } from '../../../types/v1.generated'

const props = defineProps<{ notice?: Notice }>()
const emit = defineEmits<{ close: []; saved: [] }>()
const session = useSessionStore()
const activity = useActivity()
const form = useId()
const draftForm = ref<HTMLFormElement>()
const original = props.notice
const files = ref<InstanceType<typeof NoticeFiles>>()
const items = ref([...(original?.attachments ?? [])].sort((a,b)=>(a.sortNo ?? 0)-(b.sortNo ?? 0)))
const preview = ref<Notice>()
const defaults = useSnapshot<NoticeDefaults>('/notices/draft-defaults')
const contentFormat = computed(() => original ? original.contentFormat : defaults.data.value?.contentFormat)
const rich = computed(() => isRichText(contentFormat.value ?? ''))
function dictionaryValue(code:string) {
  const options = session.dicts[code]?.filter(item=>Number(item.status)!==2) ?? []
  return String(options.find(item=>item.isDefault === true)?.value ?? '')
}
const draft = reactive<Draft>({
  attachmentFileIds:original?.attachmentFileIds ?? items.value.map(item => item.id),
  title: original?.title ?? '', content: original?.content ?? '',
  noticeType: original ? original.noticeType ?? '' : dictionaryValue('notice_type'), priority: original ? original.priority ?? '' : dictionaryValue('notice_priority'),
  audienceType: original?.audienceType ?? '', audienceIds: [...(original?.audienceIds ?? [])], remark: original?.remark ?? '',
})
const snapshot = ref(JSON.stringify(draft))
const preparing = ref(true)
async function prepare() {
  preparing.value = true
  try { await defaults.load() }
  finally { preparing.value = false }
}
onMounted(prepare)
const dirty = () => snapshot.value !== JSON.stringify(draft)
const saving = ref(false)
const attempted = ref(false)
const requestError = ref('')
watch(draft, () => { requestError.value = '' })
const { data, loading, error, load } = useSnapshot<Audience>('/notices/audience-options')
const targets = computed(() => {
  if (!data.value) return []
  switch (draft.audienceType) {
    case 'ORG': return data.value.orgs.map(item => ({ id: item.id, label: relationName(item.id,item.name) || '—' }))
    case 'ROLE': return data.value.roles.map(item => ({ id: item.id, label: relationName(item.id,item.name) || '—' }))
    case 'USER': return data.value.users.map(item => ({ id: item.id, label: [relationName(item.id,item.realName), relationName(item.id,item.orgName)].filter(Boolean).join(' · ') || '—' }))
    default: return []
  }
})
const missing = computed(() => draft.audienceIds.filter(id => !targets.value.some(row => row.id === id)))
watch(() => draft.audienceType, (type, old) => {
  if (old !== undefined) draft.audienceIds = []
  if (type && type !== 'ALL' && !data.value && !loading.value) void load()
}, { immediate: true })
const canClose = useUnsavedForm(dirty, () => saving.value || !!files.value?.busy)
async function cancel() {
  if (await canClose()) emit('close')
}
const validation = computed(() => {
  if (!attempted.value) return
  if (!draft.title.trim()) return { field:'title', message:t('notice.titleRequired') }
  if (!draft.noticeType) return { field:'noticeType', message:t('form.required', { label:t('notice.type') }) }
  if (!draft.priority) return { field:'priority', message:t('form.required', { label:t('notice.priority') }) }
  if (!draft.audienceType) return { field:'audienceType', message:t('form.required', { label:t('notice.audience') }) }
  if (draft.audienceIds.length > 2000) return { field:'audienceIds', message:t('wave.noticeTargets') }
  if (draft.audienceType !== 'ALL' && (!draft.audienceIds.length || missing.value.length)) {
    return { field:'audienceIds', message:t('notice.chooseAudience') }
  }
  if (draft.content.length > 1_000_000 && [...draft.content].length > 1_000_000) {
    return { field:'content', message:t('wave.noticeLimit') }
  }
  const text = rich.value ? htmlToText(draft.content) : draft.content
  if (!text.trim()) return { field:'content', message:t('notice.bodyRequired') }
  if (!defaults.data.value?.publishMode || !contentFormat.value || !defaults.data.value.receiptMode) {
    return { field:'defaults', message:t('parameters.selectValid') }
  }
})
async function save(previewOnly=false) {
  if (saving.value || files.value?.busy || !session.allowed(original ? 'notice.edit' : 'notice.create')) return
  attempted.value = true
  requestError.value = ''
  if (validation.value) {
    await nextTick()
    revealInvalidField(draftForm.value?.querySelector(`[data-field="${validation.value?.field}"]`))
    return
  }
  attempted.value = false
  saving.value = true
  try {
    const path = original ? '/notices/' + original.id : '/notices'
    const submitted = JSON.stringify(draft)
    const result = await request<Notice>(path + (previewOnly ? '/preview' : ''), {
      method: original && !previewOnly ? 'PUT' : 'POST',
      body: { ...draft, title: draft.title.trim(), content: rich.value ? sanitizeHtml(draft.content) : draft.content,
        version: original?.version, contentVersion: original?.contentVersion } satisfies NoticeInput,
    })
    if (previewOnly) { preview.value = result; return }
    snapshot.value = submitted
    activity.changed()
    MessagePlugin.success(t('notice.draftSaved'))
    emit('saved')
  } catch (e) { requestError.value = displayError(e as Error) }
  finally { saving.value = false }
}
</script>

<template>
  <PageDialog :preparing="preparing" :model-value="true" :title="t(original ? 'notice.editTitle' : 'notice.create.title')"
    width="min(840px,94vw)" :before-close="cancel">
    <ListQueryError v-if="!defaults.data.value" :error="defaults.error.value || t('common.noRecords')" retryable @retry="prepare" />
    <form v-if="defaults.data.value" ref="draftForm" novalidate :id="form" class="form-grid notice-form" @submit.prevent="save()">
      <Transition name="form-feedback">
        <t-alert v-if="original && original.publishMode === 'APPROVAL'" theme="warning" :message="t('notice.reapproval')" />
      </Transition>
      <label class="full-line" data-field="title"><span>{{ t('notice.titleLabel') }}<span class="required" aria-hidden="true"> *</span></span>
        <t-input v-native-field v-model="draft.title" :maxlength="200" :aria-label="t('notice.titleLabel')" :placeholder="t('notice.titleHint')" :disabled="saving"
          aria-required="true" :aria-invalid="validation?.field === 'title'" />
        <span v-if="validation?.field === 'title'" class="field-error" role="alert">{{ validation.message }}</span>
      </label>
      <label data-field="noticeType"><span>{{ t('notice.type') }}<span class="required" aria-hidden="true"> *</span></span>
        <SysDict v-model="draft.noticeType" mode="select" code="notice_type" :disabled="saving" aria-required="true" :aria-invalid="validation?.field === 'noticeType'" />
        <span v-if="validation?.field === 'noticeType'" class="field-error" role="alert">{{ validation.message }}</span>
      </label>
      <label data-field="priority"><span>{{ t('notice.priority') }}<span class="required" aria-hidden="true"> *</span></span>
        <SysDict v-model="draft.priority" mode="select" code="notice_priority" :disabled="saving" aria-required="true" :aria-invalid="validation?.field === 'priority'" />
        <span v-if="validation?.field === 'priority'" class="field-error" role="alert">{{ validation.message }}</span>
      </label>
      <label data-field="audienceType"><span>{{ t('notice.audience') }}<span class="required" aria-hidden="true"> *</span></span>
        <SysDict mode="select" code="notice_audience" v-model="draft.audienceType" :disabled="saving" aria-required="true" :aria-invalid="validation?.field === 'audienceType'" />
        <span v-if="validation?.field === 'audienceType'" class="field-error" role="alert">{{ validation.message }}</span>
      </label>
      <Transition name="form-feedback">
        <label v-if="draft.audienceType && draft.audienceType !== 'ALL'" data-field="audienceIds"><span>{{ t('notice.recipients') }}<span class="required" aria-hidden="true"> *</span></span>
          <AdaptiveSelect v-model="draft.audienceIds" :multiple-limit="2000" multiple filterable :disabled="saving || !!error || loading" :loading="loading"
            aria-required="true" :aria-invalid="validation?.field === 'audienceIds'">
            <t-option v-for="item in targets" :key="item.id" :value="item.id" :label="item.label" />
            <t-option v-for="id in missing" :key="id" :value="id" :label="t(loading ? 'common.loading' : 'notice.unavailable')" />
          </AdaptiveSelect>
          <span v-if="validation?.field === 'audienceIds'" class="field-error" role="alert">{{ validation.message }}</span>
        </label>
      </Transition>
      <ListQueryError v-if="draft.audienceType && draft.audienceType !== 'ALL'" :error="error" retryable @retry="load()" />
      <div class="full-line grid min-w-0 grid-cols-1 gap-2" data-field="content">
        <RichTextEditor v-model="draft.content" :format="contentFormat ?? ''" fixed-format required :disabled="saving" />
        <span v-if="validation?.field === 'content'" class="field-error" role="alert">{{ validation.message }}</span>
      </div>
      <NoticeFiles ref="files" :source="defaults.data.value.attachmentSource" :items="items" :disabled="saving" @change="items = $event; draft.attachmentFileIds = $event.map(item => item.id)" />
      <label>{{ t('notice.publishMode') }}<SysDict :model-value="defaults.data.value.publishMode" code="notice_publish_mode" /></label>
      <label data-field="defaults">
        {{ t('notice.receiptMode') }}<SysDict :model-value="defaults.data.value.receiptMode" code="receipt_mode" />
        <span v-if="validation?.field === 'defaults'" class="field-error" role="alert">{{ validation.message }}</span>
      </label>
      <label class="full-line">{{ t('platform.remark') }}<t-input v-native-field v-model="draft.remark" :maxlength="500" :disabled="saving" /></label>
      <Transition name="form-feedback">
        <t-alert v-if="requestError" theme="error" :message="requestError" />
      </Transition>
    </form>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="saving" @click="cancel"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="default" variant="outline" :disabled="saving || files?.busy || !defaults.data.value" @click="save(true)"><template #icon><View /></template>{{ t('notice.previewDraft') }}</t-button>
      <t-button theme="primary" type="submit" :form="form" :loading="saving"
        :disabled="!defaults.data.value || files?.busy || draft.audienceType !== 'ALL' && (loading || !!error)"><template #icon><Check /></template>{{ t('notice.saveDraft') }}</t-button>
    </template>
  </PageDialog>
  <PageDialog v-if="preview" :model-value="true" :title="t('notice.draftPreview')" width="min(820px,94vw)" @close="preview=undefined">
    <div class="grid grid-cols-1 gap-3">
      <h2>{{ preview.title }}</h2>
      <div class="flex flex-wrap items-center gap-2">
        <SysDict code="notice_type" :model-value="preview.noticeType" />
        <SysDict code="notice_priority" :model-value="preview.priority" />
        <span>{{ t('audience.' + preview.audienceType, {}, '—') }}</span>
        <SysDict code="receipt_mode" :model-value="preview.receiptMode" />
      </div>
      <NoticeContent :content="preview.content" :format="preview.contentFormat" :attachments="preview.attachments" />
    </div>
    <template #footer><t-button theme="default" variant="outline" @click="preview=undefined"><template #icon><Close /></template>{{ t('common.close') }}</t-button></template>
  </PageDialog>
</template>
<style scoped>
@media(min-width:720px) { .t-dialog .notice-form { grid-template-columns:repeat(2,minmax(0,1fr)) } }
@media (max-width: 719px) {
  .notice-form :deep(.copy-editor .editor-content) { min-height: 192px; }
}
</style>
