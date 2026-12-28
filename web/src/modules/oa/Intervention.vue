<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ElCollapseTransition, ElAlert, ElButton, ElForm, ElFormItem, ElInput, ElMessage, ElOption } from 'element-plus'
import { Close, Warning } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import { useRecordAction } from '../../hooks/useRecordAction'
import { request } from '../../utils/apiClient'
import type { OaInstanceDetail, OaForceTransferInput, OaTerminateInput, OaJumpInput } from '../../types/v1.generated'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { validId } from './formModel'
import OaPicker from './OaPicker.vue'
import ProtocolChoice from './ProtocolChoice.vue'

const props=defineProps<{detail:OaInstanceDetail; stale:boolean}>()
const emit=defineEmits<{close:[];changed:[]}>()
const session=useSessionStore()
const {perform,busy}=useRecordAction()
const selected=ref('')
const taskId=ref<string>()
const target=ref<string>()
const node=ref<string>()
const reason=ref('')
const canClose=useUnsavedForm(()=>!!selected.value || !!reason.value.trim(),()=>busy.value)
async function close() { if (await canClose()) emit('close') }
const tasks=computed(()=>props.detail.tasks?.filter(item=>item.status==='PENDING' && validId(item.id)) ?? [])
const task=computed(()=>tasks.value.find(item=>item.id===taskId.value))
const excluded=computed(()=>tasks.value.flatMap(item=>item.batchId===task.value?.batchId && validId(item.assigneeId) ? [item.assigneeId] : []))
const nodes=computed(()=>props.detail.flowGraph?.nodes?.filter(item=>item.key && item.name) ?? [])
const choices=computed(()=>[
  ...(tasks.value.length ? ['force-transfer'] : []), ...(nodes.value.length ? ['jump'] : []), 'terminate',
])
watch(selected,()=>{ taskId.value=undefined; target.value=undefined; node.value=undefined })
watch(taskId,()=>{ target.value=undefined })
const command=computed(()=>{
  const row=props.detail.instance
  if (!row?.id || row.version==null || !session.allowed('oa.monitor') || props.stale ||
      !['RETURNED','RUNNING'].includes(row.status ?? '') || !reason.value.trim()) return
  const base={version:row.version,reason:reason.value.trim()} satisfies OaTerminateInput
  const path='/oa/instances/'+row.id+'/'+selected.value
  if (selected.value==='force-transfer' && task.value?.id && validId(target.value) && !excluded.value.includes(target.value))
    return {path,body:{...base,taskId:task.value.id,targetUserId:target.value} satisfies OaForceTransferInput}
  if (selected.value==='jump' && node.value && nodes.value.some(item=>item.key===node.value))
    return {path,body:{...base,targetNodeKey:node.value} satisfies OaJumpInput}
  if (selected.value==='terminate') return {path,body:base}
})
function submit() {
  const current=command.value
  if (!current) return
  const epoch=session.epoch
  void perform(async()=>{
    if (epoch!==session.epoch || current!==command.value) return
    await request(current.path,{method:'POST',body:current.body})
    ElMessage.success(t('common.completed'))
    emit('changed')
  },t('oa.interventionConfirm',{title:props.detail.instance?.title,action:t('oa.intervention.'+selected.value)}))
}
</script>
<template>
  <PageDialog :model-value="true" append-to-body :title="t('oa.intervention')" width="min(500px,95vw)" :before-close="close">
    <Transition name="form-feedback">
      <el-alert v-if="stale" type="warning" :title="t('oa.refreshPrompt')" :closable="false" />
    </Transition>
    <el-form label-position="top" :disabled="busy || stale" @submit.prevent>
      <el-form-item required :label="t('oa.interventionAction')">
        <ProtocolChoice v-model="selected" group="intervention" :codes="choices" :label="t('oa.interventionAction')" />
      </el-form-item>
      <el-collapse-transition>
        <div v-if="selected==='force-transfer'">
          <el-form-item required :label="t('oa.task')">
            <AdaptiveSelect v-model="taskId" :aria-label="t('oa.task')" filterable clearable>
              <el-option v-for="item in tasks" :key="item.id" :label="[item.nodeName,item.assigneeName].join(' · ')" :value="item.id!" />
            </AdaptiveSelect>
          </el-form-item>
          <el-form-item required :label="t('oa.targetUser')">
            <OaPicker :model-value="target" :disabled="!task" :label="t('oa.targetUser')" kind="APPROVER" :exclude="excluded"
              @update:model-value="target=typeof $event==='string' ? $event : undefined" />
          </el-form-item>
        </div>
      </el-collapse-transition>
      <el-collapse-transition>
        <el-form-item v-if="selected==='jump'" required :label="t('oa.jumpTarget')">
          <AdaptiveSelect v-model="node" :aria-label="t('oa.jumpTarget')" filterable clearable>
            <el-option v-for="item in nodes" :key="item.key!" :value="item.key!" :label="item.name+' · '+t('oa.node.'+item.type)" />
          </AdaptiveSelect>
        </el-form-item>
      </el-collapse-transition>
      <el-form-item required :label="t('common.reason')">
        <el-input v-model="reason" :aria-label="t('common.reason')" type="textarea" maxlength="1000" :rows="3" show-word-limit />
      </el-form-item>
    </el-form>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="close">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Warning" type="danger" :disabled="!command" :loading="busy" @click="submit">{{ t('form.confirm') }}</el-button>
    </template>
  </PageDialog>
</template>
