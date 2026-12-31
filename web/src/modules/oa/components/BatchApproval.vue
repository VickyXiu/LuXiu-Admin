<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Alert as TAlert, Button as TButton, FormItem as TFormItem, Textarea as TTextarea } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed, ref, shallowRef } from 'vue'
import { CheckIcon as Check, CloseIcon as Close } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveTable, { RecordColumn } from '../../../components/AdaptiveTable'
import ListPagination from '../../../components/ListPagination.vue'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { displayError, request, resolveApiErrorMessage } from '../../../utils/apiClient'
import type { OaBatchInput, OaBatchResult, OaTaskItem } from '../../../types/v1.generated'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import StateTag from './StateTag.vue'
import { validIds } from '../model/formModel'

const props=defineProps<{items:OaTaskItem[]}>()
const emit=defineEmits<{changed:[];close:[]}>()
const session=useSessionStore()
const page=ref(1)
const size=ref(session.pagination.defaultSize)
const pending=ref(false)
const comment=ref('')
const error=ref('')
const results=shallowRef<OaBatchResult[]>()
const canClose=useUnsavedForm(()=>!results.value && !!comment.value.trim(),()=>pending.value)
async function close() { if (await canClose()) emit('close') }
const rows=computed(()=>{
  const byTask=new Map(results.value?.map(item=>[item.taskId,item]))
  return props.items.map(({task,instance})=>({id:task?.id,title:instance?.title,node:readableOaName(task?.nodeKey,task?.nodeName),result:byTask.get(task?.id)}))
})
const visible=computed(()=>rows.value.slice((page.value-1)*size.value,page.value*size.value))
async function submit() {
  if (pending.value || results.value || !session.allowed('oa.task.approve')) return
  const items=props.items.map(({task})=>({taskId:task?.id!,version:task?.version!}))
  if (!validIds(items.map(item=>item.taskId)) || items.some(item=>!Number.isInteger(item.version) || item.version<0)) {
    error.value=t('error.OA_BATCH_INVALID')
    return
  }
  pending.value=true
  error.value=''
  try {
    results.value=await request<OaBatchResult[]>('/oa/tasks/batch-approve',{
      method:'POST',body:{items,comment:comment.value.trim() || null} satisfies OaBatchInput,
    })
    page.value=1
    emit('changed')
  } catch(e) { error.value=displayError(e as Error) }
  finally { pending.value=false }
}
</script>
<template>
  <PageDialog class="batch-approval" :model-value="true" :title="t('oa.batchApprove')" width="min(760px,96vw)" :before-close="close">
    <Transition name="form-feedback">
      <t-alert v-if="!results" theme="info" :message="t('oa.batchHint',{count:items.length})" />
    </Transition>
    <AdaptiveTable :data="visible" row-key="id" data-card-below="680" max-height="42vh">
      <RecordColumn col-key="title" :title="t('oa.title')" min-width="150" />
      <RecordColumn col-key="node" :title="t('oa.step')" min-width="104" />
      <RecordColumn v-if="results" :title="t('common.result')" min-width="108">
        <template #default="{row}"><StateTag group="batch" :state="row.result?.status" /></template>
      </RecordColumn>
      <RecordColumn v-if="results" :title="t('common.reason')" min-width="200">
        <template #default="{row}">{{ row.result?.errorCode ? resolveApiErrorMessage({code:row.result.errorCode}) : '—' }}</template>
      </RecordColumn>
    </AdaptiveTable>
    <ListPagination :total="rows.length" :size="size" :page="page" @size="size=$event;page=1" @change="page=$event" />
    <Transition name="form-feedback">
      <t-form-item v-if="!results" class="batch-comment" :label="t('oa.comment')" label-align="top">
        <t-textarea v-native-field v-model="comment" :aria-label="t('oa.comment')" :disabled="pending" :maxlength="1000" :autosize="{ minRows:3, maxRows:6 }" />
      </t-form-item>
    </Transition>
    <Transition name="form-feedback"><t-alert v-if="error" theme="error" :message="error" /></Transition>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="pending" @click="close"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <t-button theme="primary" v-if="!results" :loading="pending" @click="submit"><template #icon><Check /></template>{{ t('oa.approve') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
:global(.page-dialog.batch-approval .t-dialog__body > .pager) { position:static }
.batch-comment.t-form__item { margin-bottom:0 }
</style>
