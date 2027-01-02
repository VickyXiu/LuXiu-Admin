<script setup lang="ts">
import { Button as TButton, Option as TOption, Textarea as TTextarea, MessagePlugin } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import ListQueryError from '../../../components/ListQueryError.vue'
import SysDict from '../../../components/SysDict.vue'
import { CheckIcon as Check, CloseIcon as Close, RefreshIcon as Refresh, SwapIcon as Switch } from 'tdesign-icons-vue-next'
import { onMounted, ref } from 'vue'
import { PageDialog } from '../../../components/PageOverlays'
import { usePageGuard } from '../../../hooks/workspaceState'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { useRequestError } from '../../../hooks/useRequestError'
import { ApiError, displayError, request } from '../../../utils/apiClient'
import { dateTime, fileSize, relationName } from '../../../utils/displayFormatters'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import type { FileMetadata,FileObject,FileTransfer,TransferOptions } from '../../../types/v1.generated'
import FileAccess from './FileAccess.vue'

const props = defineProps<{id:string; transfer:boolean}>()
const emit = defineEmits<{close:[]; changed:[]}>()
const session = useSessionStore()
const canWrite = session.directlyAllowed('file.manage') || (props.transfer && session.directlyAllowed('file.transfer'))
const downloadable = session.directlyAllowed('file.view','file.download','file.manage')
const path = '/files/'+props.id
const record = ref<FileObject>()
const loadError = ref('')
const form = ref({description:'',tags:[] as string[],visibility:''})
const target = ref<{ownerUserId?:string;orgId?:string}>({})
const options = ref<TransferOptions>()
const busy = ref(false)
const stale = ref(false)
const showError = useRequestError()
let snapshot = ''
const dirty = () => !!record.value && (props.transfer ? !!(target.value.ownerUserId || target.value.orgId) : snapshot !== JSON.stringify(form.value))
usePageGuard(dirty,()=>busy.value)
async function close() {
  if (await confirmFormClose(dirty(),busy.value)) emit('close')
}
async function load() {
  if (busy.value) return
  busy.value = true
  loadError.value = ''
  try {
    const row = await request<FileObject>(path)
    if (row.id !== props.id) throw new Error(t('client.failed'))
    if (props.transfer) {
      try { options.value = await request<TransferOptions>('/files/transfer-options') }
      catch (e) {
        if (!(e instanceof ApiError && [403,404,405].includes(e.status))) showError(e)
      }
    }
    target.value = {}
    form.value = {description:row.description ?? '',tags:row.tags ?? [],visibility:row.visibility ?? ''}
    snapshot = JSON.stringify(form.value)
    record.value = row
    stale.value = false
  } catch (e) {
    if (record.value) showError(e)
    else loadError.value = displayError(e as Error) || t('client.failed')
  } finally { busy.value=false }
}
onMounted(load)
async function save() {
  if (!canWrite || !record.value || busy.value || !dirty() || stale.value) return
  const {version} = record.value
  const {ownerUserId,orgId} = target.value
  const tags = [...new Set(form.value.tags.map(tag=>tag.trim()))]
  if (props.transfer && [ownerUserId,orgId].some(id=>id && !/^[1-9]\d{0,18}$/.test(id))) return MessagePlugin.warning(t('error.FILE_TRANSFER_INVALID'))
  if (!props.transfer && (tags.length>30 || tags.some(tag=>!tag || tag.length>40))) return MessagePlugin.warning(t('wave.tagHint'))
  const body:FileTransfer|FileMetadata = props.transfer
    ? {version,ownerUserId:ownerUserId || undefined,orgId:orgId || undefined}
    : {version,tags,description:form.value.description.trim(),visibility:form.value.visibility || undefined}
  busy.value = true
  try {
    await request(path+(props.transfer?'/transfer':''),{method:'PUT',body})
    emit('changed')
    emit('close')
  } catch (e) {
    if (e instanceof ApiError && e.status===409) stale.value=true
    showError(e)
  } finally { busy.value=false }
}
</script>
<template>
  <PageDialog :preparing="!record && !loadError" :model-value="true" :title="t(transfer?'files.transferTitle':'common.detail')" width="min(700px,94vw)" :before-close="close">
    <div v-if="record" class="details">
      <strong>{{ record.originalName }} · {{ fileSize(record.sizeBytes!) }}</strong>
      <template v-if="transfer">
        <p>{{ t('wave.transferHint') }}</p>
        <template v-if="options">
          <label>{{ t('wave.ownerUserId') }}
            <AdaptiveSelect v-model="target.ownerUserId" filterable clearable :disabled="busy">
              <t-option v-for="user in options.users" :key="user.id" :value="user.id!" :label="[relationName(user.id,user.name),relationName(user.id,user.username)].filter(Boolean).join(' · ') || '—'" />
            </AdaptiveSelect>
          </label>
          <label>{{ t('wave.orgId') }}
            <AdaptiveSelect v-model="target.orgId" filterable clearable :disabled="busy">
              <t-option v-for="org in options.orgs" :key="org.id" :value="org.id!" :label="relationName(org.id,org.name) || '—'" />
            </AdaptiveSelect>
          </label>
        </template>
        <small class="muted text-xs" v-else>{{ t('wave.transferId') }}</small>
      </template>
      <template v-else>
        <p>{{ record.contentType }} · {{ t('files.uploader') }} {{ relationName(record.createdBy,record.createdByName) || '—' }} · {{ dateTime(record.createdAt) }}</p>
        <small class="muted text-xs">{{ t('settings.hash') }} · {{ record.sha256 }}</small>
        <label>{{ t('wave.description') }}<t-textarea v-native-field v-model="form.description" :maxlength="500" :disabled="busy || !canWrite" /></label>
        <label>{{ t('wave.tags') }}
          <AdaptiveSelect v-model="form.tags" multiple allow-create filterable :multiple-limit="30" :disabled="busy || !canWrite">
            <t-option v-for="tag in record.tags" :key="tag" :value="tag" :label="tag" />
          </AdaptiveSelect>
          <small class="muted text-xs" v-if="canWrite">{{ t('wave.tagHint') }}</small>
        </label>
        <label>{{ t('wave.visibility') }}
          <SysDict mode="select" code="file_visibility" v-model="form.visibility" :disabled="busy || !canWrite" />
        </label>
        <div v-if="downloadable" class="file-actions flex flex-wrap items-center gap-2">
          <small class="muted text-xs" v-if="!record.canPreview">{{ t('wave.downloadInstead') }}</small>
          <FileAccess :path="path" :name="record.originalName!" :can-preview="record.canPreview" />
        </div>
      </template>
    </div>
    <ListQueryError v-else :error="loadError" />
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="busy" @click="close"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <t-button theme="default" variant="outline" v-if="stale || !record" :loading="busy" @click="load"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
      <t-button theme="primary" v-else-if="canWrite" :loading="busy" :disabled="!dirty()" @click="save"><template #icon><component :is="transfer ? Switch : Check" /></template>{{ t(transfer?'files.transfer':'common.save') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.details {display:grid; gap:12px; overflow-wrap:anywhere; grid-template-columns:minmax(0,1fr)}
.details label {display:grid; gap:8px; min-width:0}
.file-actions :deep(.t-button) { padding-inline:8px; margin:0 }
.file-actions { margin-inline-start:-8px }
.file-actions small { flex-basis:100%; padding-inline-start:8px }
</style>
