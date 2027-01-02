<script setup lang="ts">
import { FormItem as TFormItem, InputNumber as TInputNumber, Switch as TSwitch } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed } from 'vue'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { dictionaryChoices, t } from '../../configuration/composables/messageStore'
import type { Step } from '../model/flow'
import { poolActions } from '../model/policies'
import OaPicker from './OaPicker.vue'
import ProtocolChoice from './ProtocolChoice.vue'

const props = defineProps<{step:Step; readonly:boolean}>()
const session = useSessionStore()
const actions = computed(() => dictionaryChoices(session.dicts.oa_step_action)
  .filter(({value}) => props.step.candidatePool || !poolActions.some(action => action === value)))
function pool(enabled:boolean) {
  const node = props.step
  node.candidatePool = enabled
  if (!enabled && node.allowedActions) node.allowedActions = node.allowedActions.filter(a=>!poolActions.some(item=>item===a))
}
function toggle(code:string, enable:boolean) {
  const selected = new Set(props.step.allowedActions)
  if (enable) selected.add(code)
  else selected.delete(code)
  props.step.allowedActions = [...selected]
}
function hours(value:number|undefined|null) {
  const node = props.step
  if (value == null) delete node.sla
  else if (node.sla) node.sla.hours = value
  else node.sla = {hours:value,action:''}
}
function timeout(action:string) {
  if (!props.step.sla) return
  props.step.sla = {hours:props.step.sla.hours, action}
}
function escalate(value:string) {
  const sla = props.step.sla!
  sla.escalateTo = value || undefined
  delete sla.targetUserId
}
</script>
<template>
  <section class="rules">
    <h4>{{ t('oa.reviewPolicy') }}</h4>
    <t-form-item :label="t('oa.selfPolicy')">
      <ProtocolChoice code="oa_self_policy" :label="t('oa.selfPolicy')" :model-value="step.selfPolicy"
        @update:model-value="step.selfPolicy=$event || undefined" />
    </t-form-item>
    <t-form-item :label="t('oa.resubmitMode')">
      <ProtocolChoice code="oa_resubmit_mode" :label="t('oa.resubmitMode')" :model-value="step.resubmitMode"
        @update:model-value="step.resubmitMode=$event || undefined" />
    </t-form-item>
    <div v-for="key in (['skipRepeated','signatureRequired'] as const)" :key="key" class="toggle flex min-w-0 items-center justify-between gap-2 wrap-anywhere">
      <span>{{ t('oa.'+key) }}</span>
      <t-switch role="switch" :aria-checked="!!(step[key] === true)" :model-value="step[key] === true" :aria-label="t('oa.'+key)" @update:model-value="step[key]=!!$event" />
    </div>
    <Transition name="form-feedback">
      <div v-if="step.mode==='OR'" class="toggle flex min-w-0 items-center justify-between gap-2 wrap-anywhere">
        <span>{{ t('oa.candidatePool') }}</span>
        <t-switch role="switch" :aria-checked="!!(step.candidatePool===true)" :model-value="step.candidatePool===true" :aria-label="t('oa.candidatePool')" @update:model-value="pool(!!$event)" />
      </div>
    </Transition>
    <div class="toggle flex min-w-0 items-center justify-between gap-2 wrap-anywhere">
      <span>{{ t('oa.allowedActions') }}</span>
      <t-switch role="switch" :aria-checked="!!(step.allowedActions!=null)" :model-value="step.allowedActions!=null" :aria-label="t('oa.allowedActions')"
        @update:model-value="step.allowedActions=$event?[]:undefined" />
    </div>
    <Transition name="form-feedback">
      <div v-if="step.allowedActions">
        <small>{{ t('oa.actionHint') }}</small>
        <div class="actions my-3 grid gap-x-4 gap-y-2 rounded-lg p-3">
          <div v-for="{value:code,label} in actions" :key="code" class="toggle flex min-w-0 items-center justify-between gap-2 wrap-anywhere">
            <span>{{ label }}</span>
            <t-switch role="switch" :aria-checked="!!(step.allowedActions.includes(code))" size="small" :aria-label="label" :model-value="step.allowedActions.includes(code)"
              @update:model-value="toggle(code,!!$event)" />
          </div>
        </div>
      </div>
    </Transition>
    <h4>{{ t('oa.sla') }}</h4>
    <t-form-item :label="t('oa.hours')">
      <t-input-number v-native-field :model-value="step.sla?.hours" :aria-label="t('oa.hours')" theme="normal"
        :max="87600" :decimal-places="3" :placeholder="t('oa.noSla')" @update:model-value="hours" />
    </t-form-item>
    <Transition name="form-feedback">
      <div v-if="step.sla">
        <t-form-item required-mark :label="t('oa.timeoutAction')">
          <ProtocolChoice code="oa_timeout_action" :label="t('oa.timeoutAction')" :model-value="step.sla.action" @update:model-value="timeout" />
        </t-form-item>
        <template v-if="step.sla.action==='ESCALATE'">
          <t-form-item required-mark :label="t('oa.escalateTo')">
            <ProtocolChoice code="oa_escalate_to" :label="t('oa.escalateTo')" :model-value="step.sla.escalateTo"
              @update:model-value="escalate" />
          </t-form-item>
          <t-form-item v-if="step.sla.escalateTo==='USER'" required-mark :label="t('oa.targetUser')">
            <OaPicker :readonly="readonly" kind="APPROVER" :label="t('oa.targetUser')" :model-value="step.sla.targetUserId"
              @update:model-value="step.sla!.targetUserId=typeof $event==='string'?$event:undefined" />
          </t-form-item>
        </template>
      </div>
    </Transition>
  </section>
</template>
<style scoped>
.rules { margin-top:16px; border-top:1px solid var(--td-component-stroke); font-size:var(--td-font-size-body-medium) }
h4 { margin:16px 0 12px }
.toggle { line-height:1.5 }
.toggle .t-switch { flex:none }
.actions { grid-template-columns:repeat(auto-fit,minmax(min(136px,100%),1fr)); background:var(--td-bg-color-secondarycontainer) }
small { color:var(--td-text-color-secondary); line-height:1.6 }
</style>
