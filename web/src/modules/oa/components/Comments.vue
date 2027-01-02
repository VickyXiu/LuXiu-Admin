<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Button as TButton, Tag as TTag, Textarea as TTextarea, MessagePlugin } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { computed, ref, watch } from 'vue'
import { SendIcon as Promotion, RefreshIcon as Refresh } from 'tdesign-icons-vue-next'
import ListPagination from '../../../components/ListPagination.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import { usePaginatedQuery } from '../../../hooks/usePaginatedQuery'
import type { OaComment, OaCommentInput, OaInstanceDetail } from '../../../types/v1.generated'
import { request, displayError } from '../../../utils/apiClient'
import { dateTime } from '../../../utils/displayFormatters'
import { t } from '../../configuration/composables/messageStore'
import { validId } from '../model/formModel'

const props=defineProps<{detail:OaInstanceDetail; monitor?:boolean}>()
const emit=defineEmits<{draft:[dirty:boolean,busy:boolean]}>()
const content=ref('')
const mentions=ref<string[]>([])
const sending=ref(false)
const path=()=>'/oa/instances/'+props.detail.instance!.id+'/comments'
const scope=()=>props.monitor ? {scope:'ALL'} : {}
const {rows,page,total,size,loading,error,emptyText,retry,retryable,load,changeSize}=usePaginatedQuery<OaComment>(path,scope)
const participants=computed(()=>{
  const {instance,tasks,copies}=props.detail
  const map=new Map<string,string>()
  function add(id?:string|null,name?:string|null) {
    const label = readableOaName(id,name)
    if (validId(id) && label) map.set(id,label)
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
    MessagePlugin.warning(t('error.OA_MENTION_INVALID'))
    return
  }
  sending.value=true
  try {
    const body:OaCommentInput={content:content.value.trim(),mentionUserIds:[...mentions.value]}
    await request(path(),{method:'POST',query:scope(),body})
    content.value=''
    mentions.value=[]
    MessagePlugin.success(t('common.completed'))
    await load(1)
  } catch(e) { MessagePlugin.error(displayError(e as Error)) }
  finally { sending.value=false }
}
</script>
<template>
  <div class="comments">
    <t-textarea v-native-field v-model="content" :autosize="{ minRows:3, maxRows:6 }" :maxlength="2000" :disabled="sending"
      :placeholder="t('oa.writeComment')" :aria-label="t('oa.comments')" />
    <AdaptiveSelect :scroll="{ type:'virtual' }" v-model="mentions" multiple filterable clearable collapse-tags collapse-tags-tooltip
      :multiple-limit="50" :options="participants" :disabled="sending" :placeholder="t('oa.mention')" :aria-label="t('oa.mention')" />
    <div class="controls">
      <t-button theme="default" variant="outline" :loading="loading" :disabled="sending" @click="load()"><template #icon><Refresh /></template>{{ t('common.refresh') }}</t-button>
      <t-button theme="primary" :loading="sending" :disabled="!content.trim()" @click="send"><template #icon><Promotion /></template>{{ t('oa.addComment') }}</t-button>
    </div>
    <ListQueryError :error="error" :retryable="retryable" @retry="retry" />
    <p v-if="!rows.length && !error">{{ emptyText }}</p>
    <TransitionGroup name="field-row">
      <article v-for="row in rows" :key="row.id">
        <strong>{{ readableOaName(row.createdBy,row.createdByName) || '—' }}</strong> <time>{{ dateTime(row.createdAt) }}</time>
        <p>{{ row.content }}</p>
        <t-tag variant="light-outline" theme="primary" v-for="person in row.mentions" :key="person.id">@{{ readableOaName(person.id,person.name) || '—' }}</t-tag>
      </article>
    </TransitionGroup>
    <ListPagination compact :page="page" :size="size" :total="total" @change="load" @size="changeSize" />
  </div>
</template>
<style scoped>
.comments { display:grid; gap:12px; grid-template-columns:minmax(0,1fr); overflow-wrap:anywhere }
.controls { display:flex; align-items:center; justify-content:space-between; gap:8px; flex-wrap:wrap }
.controls .t-button { margin:0 }
article { border-top:1px solid var(--td-component-stroke); padding-block:12px 4px }
article p { font-size:var(--td-font-size-body-medium); line-height:1.6; white-space:pre-wrap; margin:8px 0 }
time { color:var(--td-text-color-secondary); font-size:var(--td-font-size-body-small) }
.t-tag { margin:4px; }
</style>
