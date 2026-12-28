<script setup lang="ts">
import { computed } from 'vue'
import { ElButton, ElForm, ElFormItem, ElInputNumber, ElMessageBox, ElTag } from 'element-plus'
import { Delete, Plus, Share } from '@element-plus/icons-vue'
import type { BuilderField } from '../devtools/formSchema'
import { t } from '../localization/messages'
import { isFallback, type Step } from './flow'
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
  try { await ElMessageBox.confirm(t('oa.removeLane'),t('form.confirm'),{type:'warning'}) } catch { return }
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
      <el-button v-for="(lane,i) in step.branches" :key="i" :icon="Share" text bg
        :type="i===index ? 'primary' : undefined" @click="emit('select',i)">
        {{ t('oa.lane',{n:i+1}) }} · {{ lane.nodes.length }}
      </el-button>
      <el-button v-if="!readonly" :icon="Plus" :disabled="(step.branches?.length ?? 0)>=20" @click="add">
        {{ t('oa.addLane') }}
      </el-button>
    </div>
    <template v-if="branch">
      <el-form v-if="step.type!=='PARALLEL'" label-position="top" :disabled="readonly" @submit.prevent>
        <el-form-item required :label="t('oa.priority')">
          <el-input-number v-model="branch.priority" :aria-label="t('oa.priority')" :min="0" :max="2147483647" :precision="0" :disabled="readonly" />
        </el-form-item>
        <el-tag v-if="isFallback(step,branch)">{{ t('oa.fallback') }}</el-tag>
        <small v-else-if="branch.conditions?.length">{{ t('oa.and') }}</small>
        <section v-for="(rule,i) in branch.conditions" :key="i" class="rule">
          <div class="rule-title">
            <strong>{{ t('oa.rule',{n:i+1}) }}</strong>
            <el-button v-if="!readonly" :icon="Delete" link type="danger" @click="branch!.conditions!.splice(i,1)">{{ t('common.remove') }}</el-button>
          </div>
          <ConditionEditor :rule="rule" :fields="fields" :readonly="readonly" />
        </section>
        <el-button v-if="!readonly && !isFallback(step,branch)" :icon="Plus" :disabled="(branch.conditions?.length ?? 0)>=20" @click="addRule">
          {{ t('oa.addRule') }}
        </el-button>
      </el-form>
      <el-button v-if="!readonly && (step.branches?.length ?? 0)>2" class="remove" :icon="Delete" type="danger" link @click="remove">
        {{ t('oa.removeBranch') }}
      </el-button>
    </template>
  </section>
</template>
<style scoped>
.rule-hint { color:var(--el-text-color-secondary); font-size:13px; line-height:1.6 }
.branch-links,.rule-title { display:flex; gap:6px; align-items:center; flex-wrap:wrap; margin-bottom:12px }
.branch-links .el-button { margin:0; padding-inline:9px }
.rule { border:1px solid var(--el-border-color-light); border-radius:10px; padding:12px; margin:12px 0 }
.rule-title { justify-content:space-between }
.remove { margin:14px 0 }
</style>
