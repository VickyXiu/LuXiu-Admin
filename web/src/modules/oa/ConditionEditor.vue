<script setup lang="ts">
import { computed } from 'vue'
import { ElCollapseTransition, ElFormItem, ElInput, ElOption } from 'element-plus'
import type { OaCondition } from '../../types/v1.generated'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { dictionaryLabel, t } from '../localization/messages'
import { useSessionStore } from '../identity/stores/sessionStore'
import type { BuilderField } from '../devtools/formSchema'
import { operators, ruleSources, conditionOptions } from './flow'
import OaPicker from './OaPicker.vue'
import ProtocolChoice from './ProtocolChoice.vue'

const props = defineProps<{ rule:OaCondition; fields:BuilderField[]; readonly:boolean }>()
const session = useSessionStore()
const options = computed(() => conditionOptions(props.rule,props.fields,session.dicts))
const codes = computed(() => Object.keys(session.dicts).filter(dictCode =>
  conditionOptions({...props.rule,dictCode},props.fields,session.dicts).length))
const compatible = computed(() => props.fields.filter(field=>field.kind===(props.rule.source==='FIELD'?'integer':'select')))
function change(source:string) {
  const rule = props.rule
  if (source === rule.source) return
  delete rule.field
  delete rule.dictCode
  rule.source = source
  rule.operator = ''
  rule.value = ''
}
</script>
<template>
  <el-form-item :label="t('oa.condition')" required>
    <ProtocolChoice :model-value="rule.source" group="source" :codes="ruleSources" :label="t('oa.condition')" @update:model-value="change" />
  </el-form-item>
  <el-collapse-transition>
    <el-form-item v-if="rule.source==='DICT' || rule.source==='FIELD'" :label="t('oa.field')" required>
      <AdaptiveSelect v-model="rule.field" filterable clearable :aria-label="t('oa.field')" @change="rule.value='';delete rule.dictCode">
        <el-option v-for="field in compatible" :key="field.key" :value="field.key" :label="field.label" />
      </AdaptiveSelect>
    </el-form-item>
  </el-collapse-transition>
  <el-collapse-transition>
    <el-form-item v-if="rule.source==='DICT'" :label="t('oa.dictionary')" required>
      <AdaptiveSelect v-model="rule.dictCode" filterable clearable :aria-label="t('oa.dictionary')" @change="rule.value=''">
        <el-option v-for="code in codes" :key="code" :value="code" :label="code" />
      </AdaptiveSelect>
    </el-form-item>
  </el-collapse-transition>
  <el-collapse-transition>
    <div v-if="rule.source">
      <el-form-item :label="t('oa.operator')" required>
        <ProtocolChoice v-model="rule.operator" group="op" :codes="operators(rule.source)" :label="t('oa.operator')" />
      </el-form-item>
      <el-form-item :label="t('oa.value')" required>
        <AdaptiveSelect v-if="rule.source==='DICT'" v-model="rule.value" clearable filterable :aria-label="t('oa.value')">
          <el-option v-for="entry in options" :key="String(entry.value)" :label="dictionaryLabel(rule.dictCode!,entry)" :value="String(entry.value)" />
        </AdaptiveSelect>
        <OaPicker v-else-if="rule.source==='ORG' || rule.source==='POSITION'"
          :readonly="readonly" :kind="rule.source" :model-value="rule.value" :label="t('oa.value')"
          @update:model-value="rule.value=typeof $event==='string' ? $event : ''" />
        <el-input v-else v-model="rule.value" :aria-label="t('oa.value')" maxlength="256" inputmode="decimal" clearable />
      </el-form-item>
    </div>
  </el-collapse-transition>
</template>
