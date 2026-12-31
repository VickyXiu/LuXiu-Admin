<script setup lang="ts">
import { Button as TButton, MessagePlugin } from 'tdesign-vue-next'
import { ArrowDownIcon as ArrowDown, ArrowUpIcon as ArrowUp, DeleteIcon as Delete, FolderOpenIcon as FolderOpened, AttachIcon as Paperclip, SearchIcon as Search, UploadIcon as Upload } from 'tdesign-icons-vue-next'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import { PageDialog } from '../../../components/PageOverlays'
import { ref, watch } from 'vue'
import ClearableInput from '../../../components/ClearableInput.vue'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import UploadPolicy from '../../file/components/UploadPolicy.vue'
import { useUploadPolicy } from '../../file/composables/useUploadPolicy'
import FileAccess from '../../file/components/FileAccess.vue'

import { fileSize } from '../../../utils/displayFormatters'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import type { Attachment } from '../model/collaboration'

const props = defineProps<{ items:Attachment[]; noticeId?:string; source?:string|null; disabled?:boolean }>()
const emit = defineEmits<{ change:[items:Attachment[]] }>()
const session = useSessionStore()
const policy = useUploadPolicy()
const canUpload = () => !props.noticeId && (props.source === 'DIRECT' || props.source === 'BOTH') && session.directlyAllowed('file.upload','file.manage')
const canChoose = () => !props.noticeId && (props.source === 'LIBRARY' || props.source === 'BOTH') && session.directlyAllowed('file.view','file.manage')
watch(canUpload, allowed => { if (allowed) void policy.load() }, {immediate:true})
const { busy, perform } = useRecordAction()
const file = ref<HTMLInputElement>()
const choosing = ref(false)
const keyword = ref('')
const { rows, page, size, total, error, retryable, retry, loading, load, changeSize } =
  usePaginatedQuery<Attachment>(() => '/files', () => ({ keyword:keyword.value }))
function unavailable(row: Attachment) {
  return loading.value || busy.value || props.disabled || props.items.length >= 200
    || (row.bizType === 'NOTICE_ATTACHMENT' && (!canUpload() || row.createdBy !== session.current?.userId))
    || props.items.some(item => item.id === row.id)
}
function add(item:Attachment) {
  if (props.items.length >= 200) return MessagePlugin.warning(t('wave.attachmentLimit'))
  if (!props.items.some(f => f.id === item.id)) emit('change',[...props.items,item])
  choosing.value = false
}
function upload() {
  const item = file.value?.files?.[0]
  if (!item || !canUpload() || props.disabled || props.items.length >= 200) return
  file.value!.value = ''
  void perform(async () => {
    add(await policy.upload<Attachment>(item,{bizType:'NOTICE_ATTACHMENT'}))
  })
}
function move(index:number,step:number) {
  const list = [...props.items]
  list.splice(index+step,0,...list.splice(index,1))
  emit('change',list)
}
defineExpose({ busy })
</script>
<template>
  <section v-if="items.length || canUpload() || canChoose()" class="attachments full-line">
    <div class="line">
      <strong>{{ t('notice.attachments') }}</strong>
      <template v-if="!noticeId">
        <template v-if="canUpload()">
          <input ref="file" hidden type="file" @change="upload" />
          <t-button theme="default" variant="outline" :loading="busy" :disabled="disabled || !policy.limits.value || items.length >= 200" @click="file?.click()"><template #icon><Upload /></template>{{ t('files.add') }}</t-button>
        </template>
        <t-button theme="default" variant="outline" v-if="canChoose()" :disabled="disabled || busy || items.length >= 200" @click="choosing = true; load(1)"><template #icon><FolderOpened /></template>{{ t('notice.chooseFile') }}</t-button>
      </template>
    </div>
    <small v-if="!noticeId">{{ t('wave.source'+(source || 'Unknown'), {}, '—') }}</small>
    <UploadPolicy v-if="canUpload()" :policy="policy" />
    <TransitionGroup name="field-row">
      <div v-for="(item,index) in items" :key="item.id" class="line">
        <span class="filename">{{ item.originalName }} · {{ fileSize(item.sizeBytes) }}</span>
        <FileAccess v-if="noticeId" :path="'/notices/'+noticeId+'/attachments/'+item.id" :name="item.originalName" :can-preview="item.canPreview" />
        <template v-else>
          <t-button theme="default" variant="text" :disabled="disabled || busy || index===0" @click="move(index,-1)"><template #icon><ArrowUp /></template>{{ t('common.moveUp') }}</t-button>
          <t-button theme="default" variant="text" :disabled="disabled || busy || index===items.length-1" @click="move(index,1)"><template #icon><ArrowDown /></template>{{ t('common.moveDown') }}</t-button>
          <t-button theme="default" variant="text" :disabled="disabled || busy" @click="emit('change',items.filter(f => f.id !== item.id))"><template #icon><Delete /></template>{{ t('common.remove') }}</t-button>
        </template>
      </div>
    </TransitionGroup>
    <PageDialog v-if="canChoose()" v-model="choosing" destroy-on-close class="notice-file-picker"
      :title="t('notice.chooseFile')" width="min(760px,94vw)">
      <div class="toolbar">
        <ClearableInput v-model="keyword" :aria-label="t('files.searchName')" :placeholder="t('files.searchName')" @keydown.enter.prevent="load(1)" />
        <t-button theme="primary" :loading="loading" @click="load(1)"><template #icon><Search /></template>{{ t('common.search') }}</t-button>
      </div>
      <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
      <AdaptiveTable :data="rows" :loading="loading" row-key="id" data-card-below="560">
        <RecordColumn col-key="originalName" :title="t('files.name')" :ellipsis="false">
          <template #default="{ row }"><span class="filename">{{ row.originalName }}</span></template>
        </RecordColumn>
        <RecordColumn col-key="sizeBytes" :title="t('files.fileSize')" width="120">
          <template #default="{ row }">{{ fileSize(row.sizeBytes) }}</template>
        </RecordColumn>
        <RecordColumn fixed="right" class-name="operation-column" :title="t('common.actions')" width="112" :ellipsis="false">
          <template #default="{ row }">
            <t-button theme="primary" variant="text" :disabled="unavailable(row as Attachment)" @click="add(row as Attachment)">
              <template #icon><Paperclip /></template>{{ t('table.select') }}
            </t-button>
          </template>
        </RecordColumn>
      </AdaptiveTable>
      <ListPagination :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
    </PageDialog>
  </section>
</template>
<style scoped>
.attachments { min-width:0; display:grid; grid-template-columns:minmax(0,1fr); gap:8px; margin-block:8px; overflow-wrap:anywhere }
.line { display:flex; align-items:center; gap:8px; flex-wrap:wrap }
.filename { min-width:0; max-width:100%; white-space:normal; overflow-wrap:anywhere }
.line .filename { flex:1 1 200px }
</style>
