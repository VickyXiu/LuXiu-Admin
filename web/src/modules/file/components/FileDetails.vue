<script setup lang="ts">
import { Check, Close, Refresh, Switch } from '@element-plus/icons-vue'
import { onMounted, ref } from 'vue'
import { ElButton, ElInput, ElMessage, ElOption, ElSelect } from 'element-plus'
import { PageDialog } from '../../../components/PageOverlays'
import { usePageGuard } from '../../../hooks/workspaceState'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { useRequestError } from '../../../hooks/useRequestError'
import { ApiError, request } from '../../../utils/apiClient'
import { dateTime, fileSize } from '../../../utils/displayFormatters'
import { useSessionStore } from '../../identity/stores/sessionStore'
import { t } from '../../localization/messages'
import type { FileMetadata,FileObject,FileTransfer,TransferOptions } from '../../../types/v1.generated'
import FileAccess from './FileAccess.vue'

const props = defineProps<{id:string; transfer:boolean}>()
const emit = defineEmits<{close:[]; changed:[]}>()
const session = useSessionStore()
const canWrite = session.directlyAllowed('file.manage') || (props.transfer && session.directlyAllowed('file.transfer'))
const downloadable = session.directlyAllowed('file.view','file.download','file.manage')
const path = '/files/'+props.id
const record = ref<FileObject>()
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
  } catch (e) { showError(e) }
  finally { busy.value=false }
}
onMounted(load)
async function save() {
  if (!canWrite || !record.value || busy.value || !dirty() || stale.value) return
  const {version} = record.value
  const {ownerUserId,orgId} = target.value
  const tags = [...new Set(form.value.tags.map(tag=>tag.trim()))]
  if (props.transfer && [ownerUserId,orgId].some(id=>id && !/^[1-9]\d{0,18}$/.test(id))) return ElMessage.warning(t('error.FILE_TRANSFER_INVALID'))
  if (!props.transfer && (tags.length>30 || tags.some(tag=>!tag || tag.length>40))) return ElMessage.warning(t('wave.tagHint'))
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
  <PageDialog :model-value="true" :title="t(transfer?'files.transferTitle':'common.detail')" width="min(700px,94vw)" :before-close="close">
    <div v-if="record" class="details">
      <strong>{{ record.originalName }} · {{ fileSize(record.sizeBytes!) }}</strong>
      <p>{{ t('file.id') }} · <span class="mono">{{ record.id }}</span></p>
      <p>{{ t('wave.ownerUserId') }} · {{ record.ownerUserId || record.createdBy }}　{{ t('wave.orgId') }} · {{ record.orgId || '—' }}</p>
      <template v-if="transfer">
        <p>{{ t('wave.transferHint') }}</p>
        <template v-if="options">
          <label>{{ t('wave.ownerUserId') }}
            <el-select v-model="target.ownerUserId" filterable clearable :disabled="busy">
              <el-option v-for="user in options.users" :key="user.id" :value="user.id!" :label="[user.name,user.username,user.id].filter(Boolean).join(' · ')" />
            </el-select>
          </label>
          <label>{{ t('wave.orgId') }}
            <el-select v-model="target.orgId" filterable clearable :disabled="busy">
              <el-option v-for="org in options.orgs" :key="org.id" :value="org.id!" :label="org.name+' · '+org.id" />
            </el-select>
          </label>
        </template>
        <template v-else>
          <small>{{ t('wave.transferId') }}</small>
          <label>{{ t('wave.ownerUserId') }}<el-input v-model.trim="target.ownerUserId" maxlength="19" :disabled="busy" /></label>
          <label>{{ t('wave.orgId') }}<el-input v-model.trim="target.orgId" maxlength="19" :disabled="busy" /></label>
        </template>
      </template>
      <template v-else>
        <p>{{ record.contentType }} · {{ t('files.uploader') }} {{ record.createdByName || record.createdBy }} · {{ dateTime(record.createdAt) }}</p>
        <p>{{ t('settings.bizType') }} · {{ record.bizType || '—' }}　{{ t('settings.bizId') }} · {{ record.bizId || '—' }}</p>
        <small>{{ t('settings.hash') }} · {{ record.sha256 }}</small>
        <label>{{ t('wave.description') }}<el-input v-model="form.description" type="textarea" maxlength="500" :disabled="busy || !canWrite" /></label>
        <label>{{ t('wave.tags') }}
          <el-select v-model="form.tags" multiple allow-create filterable default-first-option :multiple-limit="30" :disabled="busy || !canWrite">
            <el-option v-for="tag in record.tags" :key="tag" :value="tag" :label="tag" />
          </el-select>
          <small v-if="canWrite">{{ t('wave.tagHint') }}</small>
        </label>
        <label>{{ t('wave.visibility') }}
          <el-select v-model="form.visibility" :disabled="busy || !canWrite">
            <el-option v-for="code in ['SCOPE','ORG','PRIVATE']" :key="code" :value="code" :label="t('wave.'+code)" />
          </el-select>
        </label>
        <div v-if="downloadable">
          <small v-if="!record.canPreview">{{ t('wave.downloadInstead') }}</small>
          <FileAccess :path="path" :name="record.originalName!" :can-preview="record.canPreview" />
        </div>
      </template>
    </div>
    <p v-else-if="busy">{{ t('common.loading') }}</p>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="close">{{ t('common.close') }}</el-button>
      <el-button :icon="Refresh" v-if="stale || !record" :loading="busy" @click="load">{{ t('common.refresh') }}</el-button>
      <el-button :icon="transfer ? Switch : Check" v-else-if="canWrite" type="primary" :loading="busy" :disabled="!dirty()" @click="save">{{ t(transfer?'files.transfer':'common.save') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.details {display:grid; gap:10px; overflow-wrap:anywhere; grid-template-columns:minmax(0,1fr)}
.details label {display:grid; gap:5px; min-width:0}
</style>
