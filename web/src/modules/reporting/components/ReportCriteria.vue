<script setup lang="ts">
import { relationName } from '../../../utils/displayFormatters'
import { Input as TInput, Option as TOption } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { computed } from 'vue'
import type { DatasetOption, ReportOrg, ReportFilterOption } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { label, readableKey, reportChoices } from '../model/reportPlan'
const props = defineProps<{dataset?:DatasetOption; orgs?:ReportOrg[]; disabled?:boolean}>()
const model = defineModel<Record<string,string>>({required:true})
const fields = computed(() => (props.dataset?.filters ?? []).flatMap(({key,options:items}) => {
  if (!readableKey(key)) return []
  const field = { key, label:label(key,props.dataset?.filters) }
  if (key !== 'orgId') return [{ ...field, options:items }]
  const options = (props.orgs ?? []).flatMap(org => org.id ? [{value:org.id, label:relationName(org.id,org.name) || '—'}] : [])
  return [{ ...field, options }]
}))
function choices(key:string, items:ReportFilterOption[]) {
  const selected = model.value[key]
  const options = reportChoices(items)
  // 已保存的筛选值可能已移出可选范围，保留清空操作，避免选择器直接显示原值。
  return selected && !options.some(item => item.value === selected)
    ? [...options, {value:selected, label:'—', disabled:true}] : options
}
function update(key:string,value?:string) {
  model.value = {...model.value,[key]:value ?? ''}
}
</script>
<template>
  <div class="criteria" role="group" :aria-label="t('wave.queryFields')">
    <label v-for="field in fields" :key="field.key">{{ field.label }}
      <AdaptiveSelect v-if="field.options != null" :model-value="model[field.key]" clearable filterable :disabled="disabled"
        :title="field.options.find(item => item.value === model[field.key])?.label || undefined"
        :aria-label="field.label" @update:model-value="update(field.key,$event)">
        <t-option v-for="item in choices(field.key,field.options)" :key="item.value" v-bind="item" />
      </AdaptiveSelect>
      <t-input v-native-field v-else :model-value="model[field.key]" clearable :maxlength="255" :disabled="disabled"
        :aria-label="field.label" @update:model-value="update(field.key,$event)" />
    </label>
  </div>
</template>
<style scoped>
.criteria { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(244px,100%),1fr)); gap:8px; width:100%; min-width:0 }
.criteria label { display:grid; min-width:0; gap:4px; font-size:var(--td-font-size-body-small) }
</style>
