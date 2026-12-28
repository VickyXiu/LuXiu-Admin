<script setup lang="ts">
import { computed } from 'vue'
import { ElInput, ElOption, ElSelect } from 'element-plus'
import type { DatasetOption,ReportOrg } from '../../types/v1.generated'
import { binaryOptions, t } from '../localization/messages'
import { useSessionStore } from '../identity/stores/sessionStore'
import { statuses } from '../collaboration/model'
import { keys,label } from './reportPlan'

const props = defineProps<{dataset?:DatasetOption; orgs?:ReportOrg[]; disabled?:boolean}>()
const model = defineModel<Record<string,string>>({required:true})
const session = useSessionStore()
const accountStates = computed(() => binaryOptions(session.dicts.common_status, 'ENABLED', 'DISABLED'))
const fields = computed(()=> {
  const names = keys(props.dataset)
  if (props.dataset?.sourceType==='org_staff_summary') names.push('status')
  return [...new Set(['keyword',...names,...Object.keys(model.value)])]
})
const title = (key:string) => key==='keyword' ? t('space.search') : key==='status' ? t('common.status') : label(key,props.dataset?.fields)
function options(key:string) {
  if (key==='status' && props.dataset?.sourceType!=='notices') return accountStates.value
  const codes = key==='state' ? ['READY','TRASHED'] : key==='status' ? statuses : undefined
  return codes?.map(value => ({value, label:t('status.'+value)}))
}
function selected(key:string) {
  const value = model.value[key]
  if (key==='status' && props.dataset?.sourceType!=='notices') {
    if (value==='1') return 'ENABLED'
    if (value==='2') return 'DISABLED'
  }
  return value
}
function update(key:string,value?:string) {
  model.value = {...model.value,[key]:value ?? ''}
}
</script>
<template>
  <div class="criteria" role="group" :aria-label="t('wave.queryFields')">
    <label v-for="key in fields" :key="key">{{ title(key) }}
      <el-select v-if="key==='orgId' && orgs?.length" :model-value="model[key]" clearable filterable :disabled="disabled"
        :aria-label="title(key)" @update:model-value="update(key,$event)">
        <el-option v-for="org in orgs" :key="org.id" :value="org.id!" :label="org.name || org.id" />
      </el-select>
      <el-select v-else-if="options(key)" :model-value="selected(key)" clearable :disabled="disabled"
        :aria-label="title(key)" @update:model-value="update(key,$event)">
        <el-option v-for="item in options(key)" :key="item.value" v-bind="item" />
      </el-select>
      <el-input v-else :model-value="model[key]" clearable maxlength="255" :disabled="disabled"
        :aria-label="title(key)" @update:model-value="update(key,$event)" />
    </label>
  </div>
</template>
<style scoped>
.criteria { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(155px,100%),1fr)); gap:8px; width:100%; min-width:0 }
.criteria label { display:grid; min-width:0; gap:4px; font-size:12px }
</style>
