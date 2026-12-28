<script setup lang="ts">
import { ArrowDown, ArrowUp, Delete, FolderOpened, Paperclip, Search, Upload } from '@element-plus/icons-vue'
import TableEmpty from '../../components/TableEmpty.vue'
import { ref, watch } from 'vue'
import { ElButton, ElMessage } from 'element-plus'
import ClearableInput from '../../components/ClearableInput.vue'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import UploadPolicy from '../file/components/UploadPolicy.vue'
import { useUploadPolicy } from '../file/uploadPolicy'
import FileAccess from '../file/components/FileAccess.vue'

import { fileSize } from '../../utils/displayFormatters'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import type { Attachment } from './model'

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
  usePaginatedQuery<Attachment>(null, () => '/files', () => ({ keyword:keyword.value }))
function add(item:Attachment) {
  if (props.items.length >= 200) return ElMessage.warning(t('wave.attachmentLimit'))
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
          <el-button :icon="Upload" :loading="busy" :disabled="disabled || !policy.limits.value || items.length >= 200" @click="file?.click()">{{ t('files.add') }}</el-button>
        </template>
        <el-button :icon="FolderOpened" v-if="canChoose()" :disabled="disabled || busy || items.length >= 200" @click="choosing = !choosing; choosing && load(1)">{{ t('notice.chooseFile') }}</el-button>
      </template>
    </div>
    <small v-if="!noticeId">{{ t('wave.source'+(source || 'Unknown')) }}</small>
    <UploadPolicy v-if="canUpload()" :policy="policy" />
    <div v-for="(item,index) in items" :key="item.id" class="line">
      <span>{{ item.originalName }} · {{ fileSize(item.sizeBytes) }}</span>
      <FileAccess v-if="noticeId" :path="'/notices/'+noticeId+'/attachments/'+item.id" :name="item.originalName" :can-preview="item.canPreview" />
      <template v-else>
        <el-button :icon="ArrowUp" link :disabled="disabled || busy || index===0" @click="move(index,-1)">{{ t('common.moveUp') }}</el-button>
        <el-button :icon="ArrowDown" link :disabled="disabled || busy || index===items.length-1" @click="move(index,1)">{{ t('common.moveDown') }}</el-button>
        <el-button :icon="Delete" link :disabled="disabled || busy" @click="emit('change',items.filter(f => f.id !== item.id))">{{ t('common.remove') }}</el-button>
      </template>
    </div>
    <div v-if="choosing" class="picker">
      <div class="line">
        <ClearableInput v-model="keyword" :aria-label="t('files.searchName')" :placeholder="t('files.searchName')" @keydown.enter.prevent="load(1)" />
        <el-button :icon="Search" :loading="loading" @click="load(1)">{{ t('common.search') }}</el-button>
      </div>
      <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
      <TableEmpty v-if="!rows.length && !loading && !error" />
      <el-button link :icon="Paperclip" v-for="row in rows" :key="row.id"
        :disabled="loading || busy || disabled || items.length >= 200 || (row.bizType === 'NOTICE_ATTACHMENT' && (!canUpload() || row.createdBy !== session.current?.userId)) || items.some(f => f.id === row.id)" @click="add(row)">{{ row.originalName }} · {{ fileSize(row.sizeBytes) }}</el-button>
      <ListPagination :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
    </div>
  </section>
</template>
<style scoped>
.attachments,.picker { min-width:0; display:grid; gap:8px; margin-block:8px; overflow-wrap:anywhere }
.picker > .pager { padding-inline:0; border:0; border-top:1px solid var(--hair); border-radius:0; background:transparent }
.picker { padding:10px; border:1px solid var(--border); max-height:36vh; overflow:auto }
.line { display:flex; align-items:center; gap:8px; flex-wrap:wrap }
.line .el-input { flex:1; min-width:140px }
.picker > .el-button.is-link { justify-content:flex-start; text-align:start }
</style>
