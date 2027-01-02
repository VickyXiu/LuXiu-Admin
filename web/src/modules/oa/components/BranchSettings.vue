<script setup lang="ts">
import { Button as TButton, Form as TForm, FormItem as TFormItem, InputNumber as TInputNumber, Tag as TTag } from 'tdesign-vue-next'
import { confirmAction } from '../../../components/confirmAction'
import { vNativeField } from '../../../components/nativeField'
import { computed } from 'vue'
import { editorRowKey } from '../../../utils/editorRowKey'
import { DeleteIcon as Delete, AddIcon as Plus, ShareIcon as Share } from 'tdesign-icons-vue-next'
import type { BuilderField } from '../../devtools/model/formSchema'
import { t } from '../../configuration/composables/messageStore'
import { isFallback, type Step } from '../model/flow'
import ConditionEditor from './ConditionEditor.vue'

const props = defineProps<{ step:Step; fields:BuilderField[]; readonly:boolean; index?:number }>()
const emit = defineEmits<{select:[index?:number]}>()
const branch = computed(() => props.index == null ? undefined : props.step.branches?.[props.index])
function add() {
  const lanes = props.step.branches ??= []
  lanes.push({ nodes:[] })
  emit('select',lanes.length-1)
}
async function remove() {
  const rows = props.step.branches
  const index = props.index
  if (!rows || rows.length<=2 || index==null) return
  try { await confirmAction(t('oa.removeLane'),t('form.confirm'),t('form.confirm')) } catch { return }
  rows.splice(index,1)
  emit('select')
}
function addRule() {
  if (!branch.value) return
  const rules = branch.value.conditions ??= []
  rules.push({ source:'',operator:'',value:'' })
}
</script>
<template>
  <section>
    <p class="rule-hint">{{ t(step.type==='PARALLEL' ? 'oa.parallelHint' : step.type==='INCLUSIVE' ? 'oa.inclusiveHint' : 'oa.branchRules') }}</p>
    <div class="branch-links">
      <t-button :theme="i===index ? 'primary' : 'default'" :variant="i===index ? 'base' : 'outline'" v-for="(lane,i) in step.branches" :key="editorRowKey(lane)" @click="emit('select',i)"><template #icon><Share /></template>
        {{ t('oa.lane',{n:i+1}) }} · {{ lane.nodes.length }}
      </t-button>
      <t-button theme="default" variant="outline" v-if="!readonly" :disabled="(step.branches?.length ?? 0)>=20" @click="add"><template #icon><Plus /></template>
        {{ t('oa.addLane') }}
      </t-button>
    </div>
    <template v-if="branch">
      <t-form v-if="step.type!=='PARALLEL'" label-align="top" :disabled="readonly">
        <t-form-item required-mark :label="t('oa.priority')">
          <t-input-number v-native-field :model-value="branch.priority ?? undefined" @update:model-value="branch!.priority=$event" :aria-label="t('oa.priority')" :min="0" :max="2147483647" :decimal-places="0" :disabled="readonly" />
        </t-form-item>
        <t-tag variant="light-outline" theme="primary" v-if="isFallback(step,branch)">{{ t('oa.fallback') }}</t-tag>
        <small v-else-if="branch.conditions?.length">{{ t('oa.and') }}</small>
        <TransitionGroup name="field-row">
          <section v-for="(rule,i) in branch.conditions" :key="editorRowKey(rule)" class="rule">
            <div class="rule-title">
              <strong>{{ t('oa.rule',{n:i+1}) }}</strong>
              <t-button theme="danger" variant="text" v-if="!readonly" @click="branch!.conditions!.splice(i,1)"><template #icon><Delete /></template>{{ t('common.remove') }}</t-button>
            </div>
            <ConditionEditor :rule="rule" :fields="fields" :readonly="readonly" />
          </section>
        </TransitionGroup>
        <t-button theme="default" variant="outline" v-if="!readonly && !isFallback(step,branch)" :disabled="(branch.conditions?.length ?? 0)>=20" @click="addRule"><template #icon><Plus /></template>
          {{ t('oa.addRule') }}
        </t-button>
      </t-form>
      <t-button theme="danger" variant="text" v-if="!readonly" :disabled="(step.branches?.length ?? 0)<=2" class="remove" @click="remove"><template #icon><Delete /></template>
        {{ t('oa.removeBranch') }}
      </t-button>
    </template>
  </section>
</template>
<style scoped>
.rule-hint { color:var(--td-text-color-secondary); font-size:var(--td-font-size-body-small); line-height:1.6 }
.branch-links,.rule-title { display:flex; gap:8px; align-items:center; flex-wrap:wrap; margin-bottom:12px }
.branch-links .t-button { margin:0; padding-inline:8px }
.rule { border:1px solid var(--td-component-stroke); border-radius:8px; padding:12px; margin:12px 0 }
.rule-title { justify-content:space-between }
.remove { margin:16px 0 }
</style>
