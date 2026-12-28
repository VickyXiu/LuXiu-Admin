<script setup lang="ts">
import { Delete, Plus, RefreshRight } from '@element-plus/icons-vue'
import { computed } from 'vue'
import { ElButton, ElInput, ElOption, ElSelect } from 'element-plus'
import type { DatasetOption, ReportAggregate, ReportLimits, ReportOrg, ReportQuery } from '../../types/v1.generated'
import { t } from '../localization/messages'
import { filterValues, keys, label, output, planOf, validPlan } from './reportPlan'
import ReportCriteria from './ReportCriteria.vue'

const props = defineProps<{dataset:DatasetOption; limits?:ReportLimits; orgs?:ReportOrg[]; pending:boolean}>()
const json = defineModel<string>({required:true})
const plan = computed(()=>planOf(json.value))
const numeric = computed(()=>props.dataset.fields?.filter(f=>f.numeric && f.key) ?? [])
const title = (key:string)=>label(key,props.dataset.fields)
const allowed = computed(()=>[...new Set(output(plan.value ?? {},props.dataset))])
function change(part:ReportQuery) {
  if (!plan.value || props.pending) return
  const next = {...plan.value,...part}
  if ('groupBy' in part) delete next.dimensions
  const names = output(next,props.dataset)
  if (next.columns) {
    next.columns = next.columns.filter(k=>names.includes(k))
    if (!next.columns.length) delete next.columns
  }
  if (next.sort && !names.includes(next.sort.key ?? '')) delete next.sort
  json.value = JSON.stringify(next)
}
function measure(index:number,part?:ReportAggregate) {
  const list = [...(plan.value?.aggregates ?? [])]
  if (!part) list.splice(index,1)
  else list[index] = {...list[index],...part}
  change({aggregates:list})
}
</script>
<template>
  <section class="plan full-line" :inert="pending">
    <header><strong>{{ dataset.name }}</strong><el-button :icon="RefreshRight" @click="json='{}'">{{ t('common.reset') }}</el-button></header>
    <template v-if="plan">
      <small>{{ t('wave.planHint') }}</small>
      <div class="choices">
        <label>{{ t('reports.dimensions') }}
          <el-select multiple clearable :multiple-limit="limits?.maxDimensions" :model-value="plan.groupBy ?? plan.dimensions ?? []"
            @update:model-value="change({groupBy:$event})">
            <el-option v-for="key in keys(dataset)" :key="key" :value="key" :label="title(key)" />
          </el-select>
        </label>
        <label>{{ t('reports.metrics') }}
          <el-select multiple clearable :model-value="plan.metrics ?? []" @update:model-value="change({metrics:$event})">
            <el-option v-for="key in dataset.metrics" :key="key" :value="key" :label="title(key)" />
          </el-select>
        </label>
      </div>
      <div v-for="(agg,i) in plan.aggregates" :key="i" class="measure">
        <el-select :model-value="agg.function" :aria-label="t('wave.function')" @update:model-value="measure(i,{function:$event,field:undefined})">
          <el-option v-for="fn in ['count','sum','avg','min','max']" :key="fn" :value="fn" :label="t('wave.'+fn)" :disabled="fn!=='count' && !numeric.length" />
        </el-select>
        <el-select :disabled="!agg.function || agg.function==='count'" :model-value="agg.field" :aria-label="t('printing.field')" @update:model-value="measure(i,{field:$event})">
          <el-option v-for="field in numeric" :key="field.key!" :value="field.key!" :label="field.label ?? field.key!" />
        </el-select>
        <el-input :model-value="agg.alias ?? ''" maxlength="64" :placeholder="t('wave.alias')" :aria-label="t('wave.alias')" @update:model-value="measure(i,{alias:$event || undefined})" />
        <el-button :icon="Delete" link type="danger" @click="measure(i)">{{ t('common.remove') }}</el-button>
      </div>
      <el-button :icon="Plus" class="add" @click="measure(plan.aggregates?.length ?? 0,{function:''})">{{ t('wave.measure') }}</el-button>
      <label>{{ t('wave.output') }}
        <el-select multiple clearable :model-value="plan.columns ?? []" @update:model-value="change({columns:$event})">
          <el-option v-for="key in allowed" :key="key" :value="key" :label="title(key)" />
        </el-select>
      </label>
      <div class="choices">
        <el-select clearable :model-value="plan.sort?.key" :placeholder="t('reports.sort')" :aria-label="t('reports.sort')"
          @update:model-value="change({sort:$event?{key:$event,direction:plan.sort?.direction ?? ''}:undefined})">
          <el-option v-for="key in allowed" :key="key" :value="key" :label="title(key)" />
        </el-select>
        <el-select :disabled="!plan.sort" :model-value="plan.sort?.direction" :aria-label="t('reports.sort')" @update:model-value="change({sort:{...plan.sort,direction:$event}})">
          <el-option v-for="dir in ['ASC','DESC']" :key="dir" :value="dir" :label="t('wave.sort'+dir)" />
        </el-select>
      </div>
      <details>
        <summary>{{ t('reports.filters') }} · {{ Object.values(plan.filters ?? {}).filter(Boolean).length }}</summary>
        <small>{{ t('wave.defaultFilter') }}</small>
        <ReportCriteria :dataset="dataset" :orgs="orgs" :model-value="filterValues(plan)" @update:model-value="change({filters:$event})" />
      </details>
    </template>
    <Transition name="form-feedback">
      <p v-if="!plan || !validPlan(plan,dataset,limits)" role="alert">{{ t('error.REPORT_DEFINITION_INVALID') }}</p>
    </Transition>
  </section>
</template>
<style scoped>
.plan { display:grid; gap:10px; grid-template-columns:minmax(0,1fr); min-width:0 }
header {display:flex;align-items:center;justify-content:space-between;gap:8px}
.choices,.measure {display:grid; gap:8px; grid-template-columns:repeat(2,minmax(0,1fr))}
.measure {grid-template-columns:repeat(3,minmax(0,1fr)) auto}
.add {justify-self:start}
summary {cursor:pointer}
small {color:var(--muted)}
p {color:var(--el-color-danger)}
@media(max-width:640px){.choices {grid-template-columns:1fr}.measure {grid-template-columns:repeat(2,minmax(0,1fr))}}
</style>
