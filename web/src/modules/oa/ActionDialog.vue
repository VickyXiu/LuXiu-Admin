<script setup lang="ts">
import { computed, ref } from 'vue'
import { ElAlert, ElButton, ElForm, ElFormItem, ElInput, ElOption } from 'element-plus'
import { Check, Close } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import ListQueryError from '../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../hooks/useUnsavedForm'
import type { OaInstanceDetail, OaReturnNode, OaTask } from '../../types/v1.generated'
import { useSnapshot } from '../collaboration/activity'
import { t } from '../localization/messages'
import { acceptsEvidence, signTargets, assignmentExclusions, type ActionChoice, type Operation } from './actions'
import EvidenceEditor from './EvidenceEditor.vue'
import { validId, validIds } from './formModel'
import OaPicker from './OaPicker.vue'

const props = defineProps<{
  action: Operation; task?: OaTask; detail: OaInstanceDetail; pending: boolean
  stale: boolean; issue: string; hasEdits:boolean
}>()
const emit = defineEmits<{close: []; confirm: [choice:ActionChoice]}>()
const input = ref<ActionChoice>({})
const evidence = ref<InstanceType<typeof EvidenceEditor>>()
const mustSign = computed(() => acceptsEvidence(props.action) && props.detail.actionPolicy?.signatureRequired === true)
const busy = computed(() => !!evidence.value?.busy || props.pending)
const canClose = useUnsavedForm(() => !!evidence.value?.dirty || Object.values(input.value).some(value => value?.length), () => busy.value)
async function close() { if (await canClose()) emit('close') }
const { data:previous, load, loading, error } = useSnapshot<OaReturnNode[]>('/oa/tasks/' + props.task?.id + '/return-nodes')
if (props.action === 'return' && props.task) void load()
const targets = computed(() => props.task ? signTargets(props.task, props.detail) : [])
const blocked = computed(() => props.task ? assignmentExclusions(props.task, props.detail) : [])
const assign = computed(() => ['transfer','delegate','add-before','add-after'].includes(props.action))
const valid = computed(() => {
  const row = input.value
  if (props.stale || busy.value || loading.value || error.value || mustSign.value && !evidence.value?.signed) return false
  if (assign.value) return validId(row.targetUserId) && !blocked.value.includes(row.targetUserId)
  if (props.action === 'cc') return validIds(row.recipientIds)
  if (props.action === 'return') return !!row.targetNodeKey && previous.value?.some(node => node.key === row.targetNodeKey)
  if (props.action === 'remove-sign') return !!row.targetTaskId && targets.value.some(task => task.id === row.targetTaskId)
  return true
})
const risky = computed(() => ['reject','withdraw','remove-sign'].includes(props.action))
async function confirm() {
  if (!valid.value) return
  if (!evidence.value) return emit('confirm',input.value)
  const files=await evidence.value.prepare()
  if (valid.value && files) emit('confirm',{...input.value,...files})
}
</script>
<template>
  <PageDialog :model-value="true" append-to-body :title="t('oa.'+action)" width="min(480px,95vw)" :before-close="close">
    <p class="question">{{ t('oa.confirmAction',{title:detail.instance?.title,action:t('oa.'+action)}) }}</p>
    <Transition name="form-feedback">
      <el-alert v-if="hasEdits && !['approve','resubmit'].includes(action)" :title="t('oa.noWrite')" type="warning" :closable="false" />
    </Transition>
    <el-form label-position="top" :disabled="pending || stale" @submit.prevent>
      <el-form-item v-if="action==='return'" required :label="t('oa.targetNode')">
        <ListQueryError :error="error" retryable @retry="load()" />
        <p v-if="!loading && !error && !previous?.length">{{ t('oa.noReturn') }}</p>
        <AdaptiveSelect v-else v-model="input.targetNodeKey" :loading="loading" :aria-label="t('oa.targetNode')" filterable clearable>
          <el-option v-for="node in previous" :key="node.key!" :value="node.key!" :label="node.name!" />
        </AdaptiveSelect>
      </el-form-item>
      <el-form-item v-if="action==='remove-sign'" required :label="t('oa.targetTask')">
        <AdaptiveSelect v-model="input.targetTaskId" :aria-label="t('oa.targetTask')" filterable clearable>
          <el-option v-for="item in targets" :key="item.id" :value="item.id!"
            :label="[item.assigneeName,t('oa.kind.'+item.kind)].join(' · ')" />
        </AdaptiveSelect>
      </el-form-item>
      <el-form-item v-if="assign" required :label="t('oa.targetUser')">
        <OaPicker :label="t('oa.targetUser')" :model-value="input.targetUserId" kind="APPROVER" :exclude="blocked"
          @update:model-value="input.targetUserId=typeof $event==='string' ? $event : undefined" />
      </el-form-item>
      <el-form-item v-if="action==='cc'" required :label="t('oa.recipient')">
        <OaPicker :label="t('oa.recipient')" :model-value="input.recipientIds" kind="CC" multiple
          @update:model-value="input.recipientIds=Array.isArray($event) ? $event : []" />
      </el-form-item>
      <el-form-item :label="t('oa.comment')">
        <el-input v-model="input.comment" type="textarea" :rows="3" :aria-label="t('oa.comment')" maxlength="1000" show-word-limit />
      </el-form-item>
      <EvidenceEditor v-if="task?.id && acceptsEvidence(action)" ref="evidence" :task-id="task.id"
        :disabled="pending || stale" :required="mustSign" />
    </el-form>
    <Transition name="form-feedback">
      <el-alert v-if="issue || stale" type="error" :closable="false" :title="stale ? t('oa.refreshPrompt') : issue" />
    </Transition>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="close">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Check" :type="risky ? 'danger' : 'primary'" :loading="busy"
        :disabled="!valid" @click="confirm">{{ t('form.confirm') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>.question { overflow-wrap:anywhere; margin:0 0 16px; line-height:1.6 }</style>
