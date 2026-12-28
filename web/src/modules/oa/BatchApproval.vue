<script setup lang="ts">
import { computed, ref, shallowRef } from 'vue'
import { ElCollapseTransition, ElAlert, ElButton, ElFormItem, ElInput, ElTableColumn } from 'element-plus'
import { Check, Close } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveTable from '../../components/AdaptiveTable'
import ListPagination from '../../components/ListPagination.vue'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import { displayError, request, resolveApiErrorMessage } from '../../utils/apiClient'
import type { OaBatchInput, OaBatchResult, OaTaskItem } from '../../types/v1.generated'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import StateTag from './StateTag.vue'
import { validIds } from './formModel'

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
  return props.items.map(({task,instance})=>({id:task?.id,title:instance?.title,node:task?.nodeName,result:byTask.get(task?.id)}))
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
  <PageDialog append-to-body :model-value="true" :title="t('oa.batchApprove')" width="min(760px,96vw)" :before-close="close">
    <Transition name="form-feedback">
      <el-alert v-if="!results" :closable="false" type="info" :title="t('oa.batchHint',{count:items.length})" />
    </Transition>
    <AdaptiveTable :data="visible" row-key="id" data-card-below="680" max-height="42vh">
      <el-table-column prop="title" :label="t('oa.title')" min-width="150" />
      <el-table-column prop="node" :label="t('oa.step')" min-width="104" />
      <el-table-column v-if="results" :label="t('common.result')" min-width="108">
        <template #default="{row}"><StateTag group="batch" :state="row.result?.status" /></template>
      </el-table-column>
      <el-table-column v-if="results" :label="t('common.reason')" min-width="200">
        <template #default="{row}">{{ row.result?.errorCode ? resolveApiErrorMessage({code:row.result.errorCode}) : '—' }}</template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination :total="rows.length" :size="size" :page="page" @size="size=$event;page=1" @change="page=$event" />
    <el-collapse-transition>
      <el-form-item v-if="!results" :label="t('oa.comment')" label-position="top">
        <el-input v-model="comment" :aria-label="t('oa.comment')" :disabled="pending" type="textarea" maxlength="1000" :rows="3" show-word-limit />
      </el-form-item>
    </el-collapse-transition>
    <Transition name="form-feedback"><el-alert v-if="error" type="error" :title="error" :closable="false" /></Transition>
    <template #footer>
      <el-button :icon="Close" :disabled="pending" @click="close">{{ t('common.close') }}</el-button>
      <el-button v-if="!results" type="primary" :icon="Check" :loading="pending" @click="submit">{{ t('oa.approve') }}</el-button>
    </template>
  </PageDialog>
</template>
