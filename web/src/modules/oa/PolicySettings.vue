<script setup lang="ts">
import { computed } from 'vue'
import { ElCollapseTransition, ElFormItem, ElInputNumber, ElSwitch } from 'element-plus'
import { t } from '../localization/messages'
import type { Step } from './flow'
import { operationKey, poolActions, resubmitModes, selfPolicies, slaActions, stepActions } from './policies'
import OaPicker from './OaPicker.vue'
import ProtocolChoice from './ProtocolChoice.vue'

const props = defineProps<{step:Step; readonly:boolean}>()
const actions = computed(() => props.step.candidatePool ? [...stepActions,...poolActions] : stepActions)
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
    <el-form-item :label="t('oa.selfPolicy')">
      <ProtocolChoice group="self" :codes="selfPolicies" :label="t('oa.selfPolicy')" :model-value="step.selfPolicy"
        @update:model-value="step.selfPolicy=$event || undefined" />
    </el-form-item>
    <el-form-item :label="t('oa.resubmitMode')">
      <ProtocolChoice group="resubmit" :codes="resubmitModes" :label="t('oa.resubmitMode')" :model-value="step.resubmitMode"
        @update:model-value="step.resubmitMode=$event || undefined" />
    </el-form-item>
    <div v-for="key in (['skipRepeated','signatureRequired'] as const)" :key="key" class="toggle">
      <span>{{ t('oa.'+key) }}</span>
      <el-switch :model-value="step[key] === true" :aria-label="t('oa.'+key)" @update:model-value="step[key]=!!$event" />
    </div>
    <el-collapse-transition>
      <div v-if="step.mode==='OR'" class="toggle">
        <span>{{ t('oa.candidatePool') }}</span>
        <el-switch :model-value="step.candidatePool===true" :aria-label="t('oa.candidatePool')" @update:model-value="pool(!!$event)" />
      </div>
    </el-collapse-transition>
    <div class="toggle">
      <span>{{ t('oa.allowedActions') }}</span>
      <el-switch :model-value="step.allowedActions!=null" :aria-label="t('oa.allowedActions')"
        @update:model-value="step.allowedActions=$event?[]:undefined" />
    </div>
    <el-collapse-transition>
      <div v-if="step.allowedActions">
        <small>{{ t('oa.actionHint') }}</small>
        <div class="actions">
          <div v-for="code of actions" :key="code" class="toggle">
            <span>{{ t(operationKey(code)) }}</span>
            <el-switch size="small" :aria-label="t(operationKey(code))" :model-value="step.allowedActions.includes(code)"
              @update:model-value="toggle(code,!!$event)" />
          </div>
        </div>
      </div>
    </el-collapse-transition>
    <h4>{{ t('oa.sla') }}</h4>
    <el-form-item :label="t('oa.hours')">
      <el-input-number :model-value="step.sla?.hours" :aria-label="t('oa.hours')" :controls="false"
        :max="87600" :precision="3" :placeholder="t('oa.noSla')" @update:model-value="hours" />
    </el-form-item>
    <el-collapse-transition>
      <div v-if="step.sla">
        <el-form-item required :label="t('oa.timeoutAction')">
          <ProtocolChoice group="timeout" :codes="slaActions" :label="t('oa.timeoutAction')" :model-value="step.sla.action" @update:model-value="timeout" />
        </el-form-item>
        <template v-if="step.sla.action==='ESCALATE'">
          <el-form-item required :label="t('oa.escalateTo')">
            <ProtocolChoice group="escalate" :codes="['MANAGER','USER']" :label="t('oa.escalateTo')" :model-value="step.sla.escalateTo"
              @update:model-value="escalate" />
          </el-form-item>
          <el-form-item v-if="step.sla.escalateTo==='USER'" required :label="t('oa.targetUser')">
            <OaPicker :readonly="readonly" kind="APPROVER" :label="t('oa.targetUser')" :model-value="step.sla.targetUserId"
              @update:model-value="step.sla!.targetUserId=typeof $event==='string'?$event:undefined" />
          </el-form-item>
        </template>
      </div>
    </el-collapse-transition>
  </section>
</template>
<style scoped>
.rules { margin-top:14px; border-top:1px solid var(--el-border-color-lighter); font-size:14px }
h4 { margin:14px 0 10px }
.toggle { display:flex; align-items:center; justify-content:space-between; gap:8px; line-height:1.45; overflow-wrap:anywhere }
.toggle .el-switch { flex:none }
.actions { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(134px,100%),1fr)); gap:6px 14px; margin:10px 0; padding:10px; border-radius:8px; background:var(--el-fill-color-lighter) }
small { color:var(--el-text-color-secondary); line-height:1.6 }
</style>
