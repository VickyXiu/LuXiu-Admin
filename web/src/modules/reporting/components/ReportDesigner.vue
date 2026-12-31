<script setup lang="ts">
import { Button as TButton, Input as TInput, Option as TOption } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { DeleteIcon as Delete, AddIcon as Plus, RefreshIcon as RefreshRight } from 'tdesign-icons-vue-next'
import { computed, watch } from 'vue'
import type { DatasetOption, ReportAggregate, ReportLimits, ReportOrg, ReportQuery } from '../../../types/v1.generated'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { aggregateKey, filterValues, keys, label, output, readableKey } from '../model/reportPlan'
import ReportCriteria from './ReportCriteria.vue'

const session = useSessionStore()
const props = defineProps<{dataset:DatasetOption; limits?:ReportLimits; orgs?:ReportOrg[]; pending:boolean}>()
const model = defineModel<ReportQuery>()
const plan = computed<ReportQuery>(() => model.value ?? {})
// 聚合行以独立的本地键跟随增删，避免输入时重建控件。
const measureKeys: number[] = []
let sequence = 0
watch(() => plan.value?.aggregates?.length ?? 0, length => {
  while (measureKeys.length < length) measureKeys.push(++sequence)
  measureKeys.length = length
}, { immediate:true })
const numeric = computed(()=>props.dataset.fields?.filter(f=>f.numeric && readableKey(f.key)) ?? [])
function title(key:string) {
  const measure = plan.value?.aggregates?.find(item => aggregateKey(item) === key)
  if (measure?.alias?.trim()) return measure.alias
  if (!measure || measure.function === 'count') return label(key,props.dataset.fields)
  const operation = session.dicts.report_aggregate?.find(item => item.value === measure.function)?.label?.trim()
  return operation ? operation + ' · ' + label(measure.field!,props.dataset.fields) : '—'
}
const allowed = computed(()=>[...new Set(output(plan.value,props.dataset))])
function change(part:ReportQuery) {
  if (props.pending) return
  const next = {...plan.value,...part}
  const names = output(next,props.dataset)
  if (next.columns) {
    next.columns = next.columns.filter(k=>names.includes(k))
    if (!next.columns.length) delete next.columns
  }
  if (next.sort && !names.includes(next.sort.key ?? '')) delete next.sort
  if (next.filters) {
    next.filters = Object.fromEntries(Object.entries(next.filters).filter(([,value]) => String(value ?? '').trim()))
    if (!Object.keys(next.filters).length) delete next.filters
  }
  for (const key of ['metrics','groupBy','aggregates'] as const) if (!next[key]?.length) delete next[key]
  model.value = Object.values(next).some(Boolean) ? next : undefined
}
function measure(index:number,part?:ReportAggregate) {
  if (props.pending) return
  const list = [...(plan.value.aggregates ?? [])]
  if (!part) {
    list.splice(index,1)
    measureKeys.splice(index,1)
  } else list[index] = {...list[index],...part}
  change({aggregates:list})
}
</script>
<template>
  <section class="plan full-line min-w-0" :inert="pending">
    <header><strong>{{ dataset.name }}</strong><t-button theme="default" variant="outline" @click="model=undefined"><template #icon><RefreshRight /></template>{{ t('common.reset') }}</t-button></header>
    <small>{{ t(keys(dataset).includes('role') ? 'wave.planHint' : 'reports.countHint') }}</small>
    <div class="choices">
      <label>{{ t('reports.dimensions') }}
        <AdaptiveSelect multiple clearable :multiple-limit="limits?.maxDimensions" :model-value="plan.groupBy ?? []"
          @update:model-value="change({groupBy:$event})">
          <t-option v-for="key in keys(dataset)" :key="key" :value="key" :label="title(key)" />
        </AdaptiveSelect>
      </label>
      <label>{{ t('reports.metrics') }}
        <AdaptiveSelect multiple clearable :model-value="plan.metrics ?? []" @update:model-value="change({metrics:$event})">
          <t-option v-for="key in dataset.metrics" :key="key" :value="key" :label="title(key)" />
        </AdaptiveSelect>
      </label>
    </div>
    <TransitionGroup name="field-row">
      <div v-for="(agg,i) in plan.aggregates" :key="measureKeys[i]" class="measure">
        <AdaptiveSelect :model-value="agg.function" :aria-label="t('wave.function')" @update:model-value="measure(i,{function:$event,field:undefined})">
          <t-option v-for="item in session.dicts.report_aggregate" :key="item.value" :value="item.value" :label="item.label"
            :disabled="Number(item.status) === 2 || (item.value !== 'count' && !numeric.length)" />
        </AdaptiveSelect>
        <AdaptiveSelect :disabled="!agg.function || agg.function==='count'" :model-value="agg.field" :aria-label="t('printing.field')" @update:model-value="measure(i,{field:$event})">
          <t-option v-for="field in numeric" :key="field.key!" :value="field.key!" :label="title(field.key!)" />
        </AdaptiveSelect>
        <t-input v-native-field :model-value="agg.alias ?? ''" :maxlength="64" :placeholder="t('wave.alias')" :aria-label="t('wave.alias')" @update:model-value="measure(i,{alias:$event || undefined})" />
        <t-button theme="danger" variant="text" @click="measure(i)"><template #icon><Delete /></template>{{ t('common.remove') }}</t-button>
      </div>
    </TransitionGroup>
    <t-button theme="default" variant="outline" class="add" @click="measure(plan.aggregates?.length ?? 0,{function:''})"><template #icon><Plus /></template>{{ t('wave.measure') }}</t-button>
    <label>{{ t('wave.output') }}
      <AdaptiveSelect multiple clearable :model-value="plan.columns ?? []" @update:model-value="change({columns:$event})">
        <t-option v-for="key in allowed" :key="key" :value="key" :label="title(key)" />
      </AdaptiveSelect>
    </label>
    <div class="choices">
      <AdaptiveSelect clearable :model-value="plan.sort?.key" :placeholder="t('reports.sort')" :aria-label="t('reports.sort')"
        @update:model-value="change({sort:$event?{key:$event,direction:plan.sort?.direction ?? ''}:undefined})">
        <t-option v-for="key in allowed" :key="key" :value="key" :label="title(key)" />
      </AdaptiveSelect>
      <AdaptiveSelect :disabled="!plan.sort" :model-value="plan.sort?.direction" :aria-label="t('reports.sort')" @update:model-value="change({sort:{...plan.sort,direction:$event}})">
        <t-option v-for="item in session.dicts.report_sort_direction" :key="item.value" :value="item.value" :label="item.label" :disabled="Number(item.status) === 2" />
      </AdaptiveSelect>
    </div>
    <details>
      <summary>{{ t('reports.filters') }} · {{ Object.values(plan.filters ?? {}).filter(Boolean).length }}</summary>
      <small>{{ t('wave.defaultFilter') }}</small>
      <ReportCriteria :dataset="dataset" :orgs="orgs" :model-value="filterValues(plan)" @update:model-value="change({filters:$event})" />
    </details>
  </section>
</template>
<style scoped>
.plan { display:grid; gap:12px; grid-template-columns:minmax(0,1fr); min-width:0 }
header {display:flex;align-items:center;justify-content:space-between;gap:8px}
.choices,.measure {display:grid; gap:8px; grid-template-columns:repeat(2,minmax(0,1fr))}
.measure {grid-template-columns:repeat(3,minmax(0,1fr)) auto}
.add {justify-self:start}
summary {cursor:pointer}
small {color:var(--muted)}
@media(max-width:640px){.choices {grid-template-columns:1fr}.measure {grid-template-columns:repeat(2,minmax(0,1fr))}}
</style>
