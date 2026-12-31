<script setup lang="ts">
import { readableOaName } from '../composables/useOaOptions'
import { Alert as TAlert, Button as TButton, Form as TForm, FormItem as TFormItem, Option as TOption, Textarea as TTextarea } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed, ref } from 'vue'
import { CheckIcon as Check, CloseIcon as Close } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useUnsavedForm } from '../../../hooks/useUnsavedForm'
import type { OaInstanceDetail, OaReturnNode, OaTask } from '../../../types/v1.generated'
import { useSnapshot } from '../../collaboration/composables/useActivity'
import { t } from '../../configuration/composables/messageStore'
import { acceptsEvidence, signTargets, assignmentExclusions, type ActionChoice, type Operation } from '../model/actions'
import EvidenceEditor from './EvidenceEditor.vue'
import { validId, validIds } from '../model/formModel'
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
  <PageDialog :model-value="true" :title="t('oa.'+action)" width="min(480px,95vw)" :before-close="close">
    <p class="question">{{ t('oa.confirmAction',{title:detail.instance?.title,action:t('oa.'+action)}) }}</p>
    <Transition name="form-feedback">
      <t-alert v-if="hasEdits && !['approve','resubmit'].includes(action)" :title="t('oa.noWrite')" theme="warning" />
    </Transition>
    <t-form label-align="top" :disabled="pending || stale">
      <t-form-item v-if="action==='return'" required-mark :label="t('oa.targetNode')">
        <ListQueryError :error="error" retryable @retry="load()" />
        <p v-if="!loading && !error && !previous?.length">{{ t('oa.noReturn') }}</p>
        <AdaptiveSelect :disabled="pending || stale" v-else v-model="input.targetNodeKey" :loading="loading" :aria-label="t('oa.targetNode')" filterable clearable>
          <t-option v-for="node in previous" :key="node.key!" :value="node.key!" :label="readableOaName(node.key,node.name) || '—'" />
        </AdaptiveSelect>
      </t-form-item>
      <t-form-item v-if="action==='remove-sign'" required-mark :label="t('oa.targetTask')">
        <AdaptiveSelect :disabled="pending || stale" v-model="input.targetTaskId" :aria-label="t('oa.targetTask')" filterable clearable>
          <t-option v-for="item in targets" :key="item.id" :value="item.id!"
            :label="[readableOaName(item.assigneeId,item.assigneeName) || '—',t('oa.kind.'+item.kind, {}, '—')].join(' · ')" />
        </AdaptiveSelect>
      </t-form-item>
      <t-form-item v-if="assign" required-mark :label="t('oa.targetUser')">
        <OaPicker :label="t('oa.targetUser')" :model-value="input.targetUserId" kind="APPROVER" :exclude="blocked"
          @update:model-value="input.targetUserId=typeof $event==='string' ? $event : undefined" />
      </t-form-item>
      <t-form-item v-if="action==='cc'" required-mark :label="t('oa.recipient')">
        <OaPicker :label="t('oa.recipient')" :model-value="input.recipientIds" kind="CC" multiple
          @update:model-value="input.recipientIds=Array.isArray($event) ? $event : []" />
      </t-form-item>
      <t-form-item :label="t('oa.comment')">
        <t-textarea v-native-field v-model="input.comment" :autosize="{ minRows:3, maxRows:6 }" :aria-label="t('oa.comment')" :maxlength="1000" />
      </t-form-item>
      <EvidenceEditor v-if="task?.id && acceptsEvidence(action)" ref="evidence" :task-id="task.id"
        :disabled="pending || stale" :required="mustSign" />
    </t-form>
    <Transition name="form-feedback">
      <t-alert v-if="issue || stale" theme="error" :title="stale ? t('oa.refreshPrompt') : issue" />
    </Transition>
    <template #footer>
      <t-button theme="default" variant="outline" :disabled="busy" @click="close"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button :theme="risky ? 'danger' : 'primary'" :loading="busy"
        :disabled="!valid" @click="confirm"><template #icon><Check /></template>{{ t('form.confirm') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>.question { overflow-wrap:anywhere; margin:0 0 16px; line-height:1.6 }</style>
