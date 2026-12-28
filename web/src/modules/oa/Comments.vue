<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ElButton, ElInput, ElMessage, ElSelectV2, ElTag } from 'element-plus'
import { Promotion, Refresh } from '@element-plus/icons-vue'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import type { OaComment, OaCommentInput, OaInstanceDetail } from '../../types/v1.generated'
import { request, displayError } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import { t } from '../localization/messages'
import { validId } from './formModel'

const props=defineProps<{detail:OaInstanceDetail; monitor?:boolean}>()
const emit=defineEmits<{draft:[dirty:boolean,busy:boolean]}>()
const content=ref('')
const mentions=ref<string[]>([])
const sending=ref(false)
const path=()=>'/oa/instances/'+props.detail.instance!.id+'/comments'
const scope=()=>props.monitor ? {scope:'ALL'} : {}
const {rows,page,total,size,loading,error,emptyText,retry,retryable,load,changeSize}=usePaginatedQuery<OaComment>(null,path,scope)
const participants=computed(()=>{
  const {instance,tasks,copies}=props.detail
  const map=new Map<string,string>()
  function add(id?:string|null,name?:string|null) {
    if (validId(id) && name?.trim()) map.set(id,name.trim())
  }
  add(instance?.initiatorId,instance?.initiatorName)
  for (const task of tasks ?? []) if (task.activatedAt) add(task.assigneeId,task.assigneeName)
  for (const cc of copies ?? []) add(cc.recipientId,cc.recipientName)
  return Array.from(map,([value,name])=>({value,label:'@'+name}))
})
watch(()=>[!!content.value.trim() || !!mentions.value.length,sending.value] as const,([dirty,busy])=>emit('draft',dirty,busy))
void load()
async function send() {
  if (sending.value || !content.value.trim()) return
  if (mentions.value.some(id=>!participants.value.some(item=>item.value===id))) {
    ElMessage.warning(t('error.OA_MENTION_INVALID'))
    return
  }
  sending.value=true
  try {
    const body:OaCommentInput={content:content.value.trim(),mentionUserIds:[...mentions.value]}
    await request(path(),{method:'POST',query:scope(),body})
    content.value=''
    mentions.value=[]
    ElMessage.success(t('common.completed'))
    await load(1)
  } catch(e) { ElMessage.error(displayError(e as Error)) }
  finally { sending.value=false }
}
</script>
<template>
  <div class="comments">
    <el-input v-model="content" type="textarea" :rows="3" maxlength="2000" show-word-limit :disabled="sending"
      :placeholder="t('oa.writeComment')" :aria-label="t('oa.comments')" />
    <el-select-v2 v-model="mentions" multiple filterable clearable collapse-tags collapse-tags-tooltip
      :multiple-limit="50" :options="participants" :disabled="sending" :placeholder="t('oa.mention')" :aria-label="t('oa.mention')" />
    <div class="controls">
      <el-button :icon="Refresh" :loading="loading" :disabled="sending" @click="load()">{{ t('common.refresh') }}</el-button>
      <el-button type="primary" :icon="Promotion" :loading="sending" :disabled="!content.trim()" @click="send">{{ t('oa.addComment') }}</el-button>
    </div>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <p v-if="!rows.length && !error">{{ emptyText }}</p>
    <TransitionGroup name="field-row">
      <article v-for="row in rows" :key="row.id">
        <strong>{{ row.createdByName || '—' }}</strong> <time>{{ dateTime(row.createdAt) }}</time>
        <p>{{ row.content }}</p>
        <el-tag v-for="person in row.mentions" :key="person.id" size="small">@{{ person.name }}</el-tag>
      </article>
    </TransitionGroup>
    <ListPagination compact :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
  </div>
</template>
<style scoped>
.comments { display:grid; gap:10px; grid-template-columns:minmax(0,1fr); overflow-wrap:anywhere }
.controls { display:flex; align-items:center; justify-content:space-between; gap:6px; flex-wrap:wrap }
.controls .el-button { margin:0 }
article { border-top:1px solid var(--el-border-color-lighter); padding-block:10px 2px }
article p { font-size:14px; line-height:1.6; white-space:pre-wrap; margin:6px 0 }
time { color:var(--el-text-color-secondary); font-size:12px }
.el-tag { max-width:100%; margin:3px; white-space:normal; height:auto; line-height:1.6 }
</style>
