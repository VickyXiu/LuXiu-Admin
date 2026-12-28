<script setup lang="ts">
import { Check, Close, View } from '@element-plus/icons-vue'
import { computed, onMounted, reactive, ref, useId, watch } from 'vue'
import { ElCollapseTransition, ElAlert, ElButton, ElInput, ElMessage, ElOption } from 'element-plus'
import { PageDialog } from '../../components/PageOverlays'
import SysDict from '../../components/SysDict.vue'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import NoticeContent from '../notice/components/NoticeContent.vue'
import NoticeFiles from './NoticeFiles.vue'
import RichTextEditor from '../../components/RichTextEditor.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import { displayError, request } from '../../utils/apiClient'
import { htmlToText, isRichText, sanitizeHtml } from '../../utils/sanitizeHtml'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { useActivity, useSnapshot } from './activity'
import type { Draft, Audience, Notice } from './model'
import type { NoticeDefaults, NoticeInput } from '../../types/v1.generated'

const props = defineProps<{ notice?: Notice }>()
const emit = defineEmits<{ close: []; saved: [] }>()
const session = useSessionStore()
const activity = useActivity()
const form = useId()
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
const prepare = () => defaults.load()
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
    case 'ORG': return data.value.orgs.map(item => ({ id: item.id, label: item.name }))
    case 'ROLE': return data.value.roles.map(item => ({ id: item.id, label: item.name + ' · ' + item.code }))
    case 'USER': return data.value.users.map(item => ({ id: item.id, label: [item.realName, item.orgName].filter(Boolean).join(' · ') }))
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
  if (!attempted.value) return ''
  if (!draft.audienceType) return t('form.required', { label:t('notice.audience') })
  if (!draft.noticeType) return t('form.required', { label:t('notice.type') })
  if (!draft.priority) return t('form.required', { label:t('notice.priority') })
  if (!defaults.data.value?.publishMode || !contentFormat.value || !defaults.data.value.receiptMode) return t('parameters.selectValid')
  if (draft.audienceIds.length > 2000) return t('wave.noticeTargets')
  if (!draft.title.trim()) return t('notice.titleRequired')
  if (draft.content.length > 1_000_000 && [...draft.content].length > 1_000_000) return t('wave.noticeLimit')
  const text = rich.value ? htmlToText(draft.content) : draft.content
  if (!text.trim()) return t('notice.bodyRequired')
  if (draft.audienceType !== 'ALL' && (!draft.audienceIds.length || missing.value.length)) {
    return t('notice.chooseAudience')
  }
  return ''
})
async function save(previewOnly=false) {
  if (saving.value || files.value?.busy || !session.allowed(original ? 'notice.edit' : 'notice.create')) return
  attempted.value = true
  requestError.value = ''
  if (validation.value) return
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
    ElMessage.success(t('notice.draftSaved'))
    emit('saved')
  } catch (e) { requestError.value = displayError(e as Error) }
  finally { saving.value = false }
}
</script>

<template>
  <PageDialog :model-value="true" :title="t(original ? 'notice.editTitle' : 'notice.create.title')"
    width="min(840px,94vw)" :before-close="cancel">
    <ListQueryError :error="defaults.error.value" retryable @retry="prepare" />
    <p v-if="defaults.loading.value">{{ t('common.loading') }}</p>
    <form v-if="defaults.data.value" :id="form" class="form-grid notice-form" @submit.prevent="save()">
      <Transition name="form-feedback">
        <el-alert v-if="original && original.publishMode === 'APPROVAL'" type="warning" :closable="false" :title="t('notice.reapproval')" />
      </Transition>
      <label class="full-line">{{ t('notice.titleLabel') }}
        <el-input v-model="draft.title" maxlength="200" :aria-label="t('notice.titleLabel')" :placeholder="t('notice.titleHint')" :disabled="saving" />
      </label>
      <label>{{ t('notice.type') }} *<SysDict v-model="draft.noticeType" mode="select" code="notice_type" :disabled="saving" /></label>
      <label>{{ t('notice.priority') }} *<SysDict v-model="draft.priority" mode="select" code="notice_priority" :disabled="saving" /></label>
      <NoticeFiles ref="files" :source="defaults.data.value.attachmentSource" :items="items" :disabled="saving" @change="items = $event; draft.attachmentFileIds = $event.map(item => item.id)" />
      <RichTextEditor v-model="draft.content" :format="contentFormat ?? ''" fixed-format :disabled="saving" />
      <label>{{ t('notice.publishMode') }}<SysDict :model-value="defaults.data.value.publishMode" code="notice_publish_mode" /></label>
      <label>{{ t('notice.receiptMode') }}<SysDict :model-value="defaults.data.value.receiptMode" code="receipt_mode" /></label>
      <label>{{ t('notice.audience') }} *
        <AdaptiveSelect v-model="draft.audienceType" :disabled="saving">
          <el-option v-for="type in ['ALL','ORG','ROLE','USER']" :key="type" :value="type" :label="t('audience.' + type)" />
        </AdaptiveSelect>
      </label>
      <el-collapse-transition>
        <label v-if="draft.audienceType && draft.audienceType !== 'ALL'">{{ t('notice.recipients') }}
          <AdaptiveSelect v-model="draft.audienceIds" :multiple-limit="2000" multiple filterable :disabled="saving || !!error || loading" :loading="loading">
            <el-option v-for="item in targets" :key="item.id" :value="item.id" :label="item.label" />
            <el-option v-for="id in missing" :key="id" :value="id" :label="t(loading ? 'common.loading' : 'notice.unavailable')" />
          </AdaptiveSelect>
        </label>
      </el-collapse-transition>
      <ListQueryError v-if="draft.audienceType && draft.audienceType !== 'ALL'" :error="error" retryable @retry="load()" />
      <label class="full-line">{{ t('platform.remark') }}<el-input v-model="draft.remark" maxlength="500" :disabled="saving" /></label>
      <Transition name="form-feedback">
        <el-alert v-if="validation || requestError" type="error" :closable="false" :title="validation || requestError" />
      </Transition>
    </form>
    <template #footer>
      <el-button :icon="Close" :disabled="saving" @click="cancel">{{ t('common.cancel') }}</el-button>
      <el-button :icon="View" :disabled="saving || files?.busy || !defaults.data.value" @click="save(true)">{{ t('notice.previewDraft') }}</el-button>
      <el-button :icon="Check" type="primary" native-type="submit" :form="form" :loading="saving"
        :disabled="!defaults.data.value || files?.busy || draft.audienceType !== 'ALL' && (loading || !!error)">{{ t('notice.saveDraft') }}</el-button>
    </template>
  </PageDialog>
  <PageDialog v-if="preview" :model-value="true" append-to-body :title="t('notice.draftPreview')" width="min(820px,94vw)" @close="preview=undefined">
    <h2>{{ preview.title }}</h2>
    <SysDict code="notice_type" :model-value="preview.noticeType" />
    <SysDict code="notice_priority" :model-value="preview.priority" />
    <p>{{ t('audience.' + preview.audienceType) }} · <SysDict code="receipt_mode" :model-value="preview.receiptMode" /></p>
    <NoticeContent :content="preview.content" :format="preview.contentFormat" :attachments="preview.attachments" />
    <template #footer><el-button :icon="Close" @click="preview=undefined">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
<style scoped>
@media(min-width:720px) { .el-dialog .notice-form { grid-template-columns:repeat(2,minmax(0,1fr)) } }
</style>
