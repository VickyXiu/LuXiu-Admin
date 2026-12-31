<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Alert as TAlert, Button as TButton, Form as TForm, FormItem as TFormItem, Option as TOption, Textarea as TTextarea, MessagePlugin } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed, ref, watch } from 'vue'
import { CloseIcon as Close, ErrorCircleIcon as Warning } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { request } from '../../../utils/apiClient'
import type { OaInstanceDetail, OaForceTransferInput, OaTerminateInput, OaJumpInput } from '../../../types/v1.generated'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { validId } from '../model/formModel'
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
function available(value:string) {
  if (value==='force-transfer') return !!tasks.value.length
  if (value==='jump') return !!nodes.value.length
  return value==='terminate'
}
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
    MessagePlugin.success(t('common.completed'))
    emit('changed')
  },t('oa.interventionConfirm',{title:props.detail.instance?.title,action:t('oa.intervention.'+selected.value)}))
}
</script>
<template>
  <PageDialog :model-value="true" :title="t('oa.intervention')" width="min(500px,95vw)" :before-close="close">
    <Transition name="form-feedback">
      <t-alert v-if="stale" theme="warning" :title="t('oa.refreshPrompt')" />
    </Transition>
    <t-form label-align="top" :disabled="busy || stale">
      <t-form-item required-mark :label="t('oa.interventionAction')">
        <ProtocolChoice v-model="selected" code="oa_intervention_action" :filter="available" :label="t('oa.interventionAction')" />
      </t-form-item>
      <Transition name="form-feedback">
        <div v-if="selected==='force-transfer'">
          <t-form-item required-mark :label="t('oa.task')">
            <AdaptiveSelect :disabled="busy || stale" v-model="taskId" :aria-label="t('oa.task')" filterable clearable>
              <t-option v-for="item in tasks" :key="item.id" :label="[readableOaName(item.nodeKey,item.nodeName) || '—',readableOaName(item.assigneeId,item.assigneeName) || '—'].join(' · ')" :value="item.id!" />
            </AdaptiveSelect>
          </t-form-item>
          <t-form-item required-mark :label="t('oa.targetUser')">
            <OaPicker :model-value="target" :disabled="!task" :label="t('oa.targetUser')" kind="APPROVER" :exclude="excluded"
              @update:model-value="target=typeof $event==='string' ? $event : undefined" />
          </t-form-item>
        </div>
      </Transition>
      <Transition name="form-feedback">
        <t-form-item v-if="selected==='jump'" required-mark :label="t('oa.jumpTarget')">
          <AdaptiveSelect :disabled="busy || stale" v-model="node" :aria-label="t('oa.jumpTarget')" filterable clearable>
            <t-option v-for="item in nodes" :key="item.key!" :value="item.key!" :label="(readableOaName(item.key,item.name) || '—')+' · '+t('oa.node.'+item.type, {}, '—')" />
          </AdaptiveSelect>
        </t-form-item>
      </Transition>
      <t-form-item required-mark :label="t('common.reason')">
        <t-textarea v-native-field v-model="reason" :aria-label="t('common.reason')" :maxlength="1000" :autosize="{ minRows:3, maxRows:6 }" />
      </t-form-item>
    </t-form>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="busy" @click="close"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="danger" :disabled="!command" :loading="busy" @click="submit"><template #icon><Warning /></template>{{ t('form.confirm') }}</t-button>
    </template>
  </PageDialog>
</template>
