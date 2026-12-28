<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { ElAlert, ElButton, ElDatePicker, ElEmpty, ElForm, ElFormItem, ElMessage } from 'element-plus'
import { Close, Refresh } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import EChart from '../../components/EChart.vue'
import type { ChartOption, ChartPalette } from '../../components/chartEngine'
import ExportDropdown from '../../components/ExportDropdown.vue'
import ListPagination from '../../components/ListPagination.vue'
import ListQueryError from '../../components/ListQueryError.vue'
import { request, displayError, saveBlob } from '../../utils/apiClient'
import { queryClient, queryScope } from '../../utils/queryClient'
import type { OaStatistics } from '../../types/v1.generated'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t, localeState } from '../localization/messages'
import OaPicker from './OaPicker.vue'
import { validId } from './formModel'

defineEmits<{close:[]}>()
const session=useSessionStore()
const definitionId=ref<string>()
const start=ref<Date>()
const end=ref<Date>()
const exporting=ref(false)
const filters=computed(()=>({
  definitionId:definitionId.value, from:start.value?.toISOString(), to:end.value?.toISOString(),
}))
const invalid=computed(()=>!!(start.value && end.value && start.value>=end.value))
const permitted=computed(()=>session.allowed('oa.monitor') && !invalid.value)
const {data,isFetching,error,refetch}=useQuery({
  queryKey:computed(()=>['oa-statistics',queryScope.value,localeState.code,filters.value] as const),
  queryFn:({signal,queryKey})=>request<OaStatistics>('/oa/instances/statistics',{signal,query:queryKey[3]}),
  enabled:permitted, gcTime:0,
},queryClient)
const metrics=computed(()=>[
  ['oa.started',data.value?.started ?? '—'],['oa.state.APPROVED',data.value?.approved ?? '—'],
  ['oa.state.REJECTED',data.value?.rejected ?? '—'],
  ['oa.approvalRate',data.value?.approvalRate == null ? '—' : data.value.approvalRate+'%'],
  ['oa.averageHours',data.value?.averageHours ?? '—'],
] as const)
const outcomes=computed(()=>{
  const {approved,rejected}=data.value ?? {}
  if (!approved && !rejected) return
  const slices=[{name:t('oa.state.APPROVED'),value:approved},{name:t('oa.state.REJECTED'),value:rejected}]
  return (palette:ChartPalette):ChartOption=>({
    color:[palette.accent,'#e99358'],
    tooltip:{trigger:'item',confine:true,renderMode:'richText'},
    legend:{bottom:0,textStyle:{color:palette.muted}},
    series:[{type:'pie',radius:['55%','78%'],center:['50%','43%'],label:{show:false},
      itemStyle:{borderWidth:2,borderColor:palette.panel,borderRadius:5},data:slices}],
  })
})
const page=ref(1)
const size=ref(session.pagination.defaultSize)
watch([data,size],()=>{page.value=1})
const ranks=computed(()=>data.value?.timeouts?.slice((page.value-1)*size.value,page.value*size.value) ?? [])
const timeouts=computed(()=>{
  const counts=ranks.value.map(item=>item.count ?? 0)
  const names=ranks.value.map(item=>[item.nodeName,item.processName].filter(Boolean).join('\n'))
  return (palette:ChartPalette):ChartOption=>({
    grid:{top:10,bottom:24,left:120,right:44},
    tooltip:{trigger:'axis',confine:true,renderMode:'richText',axisPointer:{type:'shadow'}},
    xAxis:{type:'value',minInterval:1,splitLine:{lineStyle:{color:palette.border}},axisLabel:{color:palette.muted}},
    yAxis:{type:'category',inverse:true,data:names,axisLabel:{width:108,lineHeight:16,overflow:'truncate',color:palette.ink,interval:0},
      axisTick:{show:false},axisLine:{show:false}},
    series:[{type:'bar',data:counts,barMaxWidth:18,itemStyle:{color:palette.accent,borderRadius:[0,5,5,0]},
      label:{show:true,position:'right',color:palette.ink}}],
  })
})
async function download(format:'xlsx'|'csv') {
  if (exporting.value || !permitted.value || !validId(definitionId.value)) return
  exporting.value=true
  try {
    const file=await request<Blob>('/oa/instances/export',{blob:true,query:{...filters.value,format}})
    saveBlob(file,t('oa.ledger')+'.'+format)
  } catch(e) { ElMessage.error(displayError(e as Error)) }
  finally { exporting.value=false }
}
</script>
<template>
  <PageDialog :model-value="true" append-to-body :title="t('oa.statistics')" width="min(1000px,96vw)" @close="$emit('close')">
    <el-form class="stats-filters" label-position="top" :disabled="exporting" @submit.prevent>
      <el-form-item :label="t('oa.workflow')">
        <OaPicker kind="PROCESS" :label="t('oa.workflow')" :model-value="definitionId"
          @update:model-value="definitionId=typeof $event==='string' ? $event : undefined" />
      </el-form-item>
      <el-form-item :label="t('monitor.from')">
        <el-date-picker v-model="start" type="datetime" :aria-label="t('monitor.from')" style="width:100%" />
      </el-form-item>
      <el-form-item :label="t('monitor.to')">
        <el-date-picker v-model="end" type="datetime" :aria-label="t('monitor.to')" style="width:100%" />
      </el-form-item>
    </el-form>
    <div class="stats-tools">
      <small>{{ t('oa.ledgerHint') }}</small>
      <el-button :icon="Refresh" :disabled="!permitted" :loading="isFetching" @click="refetch()">{{ t('common.refresh') }}</el-button>
      <ExportDropdown :loading="exporting" :label="t('oa.exportLedger')" :disabled="!permitted || !definitionId" @select="download" />
    </div>
    <el-alert v-if="invalid" :title="t('oa.deadline')" type="warning" :closable="false" />
    <ListQueryError v-else-if="error" :error="displayError(error)" retryable @retry="refetch()" />
    <div v-else-if="data && permitted" class="overview">
      <dl>
        <div v-for="[label,value] in metrics" :key="label"><dt>{{ t(label) }}</dt><dd>{{ value }}</dd></div>
      </dl>
      <article>
        <h3>{{ t('oa.outcomes') }}</h3>
        <EChart v-if="outcomes" :option="outcomes" :aria-label="t('oa.outcomes')" style="height:220px" />
        <el-empty v-else :image-size="64" :description="t('common.noRecords')" />
      </article>
      <article>
        <h3>{{ t('oa.timeouts') }}</h3>
        <template v-if="ranks.length">
          <div class="bars"><EChart :option="timeouts" :aria-label="t('oa.timeouts')" :style="{height:Math.max(210,ranks.length*42+44)+'px'}" /></div>
          <ListPagination :page="page" :size="size" :total="data.timeouts!.length" @change="page=$event" @size="size=$event" />
        </template>
        <el-empty v-else :image-size="64" :description="t('common.noRecords')" />
      </article>
    </div>
    <p v-else-if="isFetching">{{ t('common.loading') }}</p>
    <template #footer><el-button :icon="Close" :disabled="exporting" @click="$emit('close')">{{ t('common.close') }}</el-button></template>
  </PageDialog>
</template>
<style scoped>
.stats-filters,dl,.overview { display:grid; gap:var(--gap,14px); grid-template-columns:1.3fr 1fr 1fr; overflow-wrap:anywhere }
.stats-filters > * { min-width:0; margin-bottom:0 }
.stats-tools { margin-block:14px; display:flex; align-items:center; flex-wrap:wrap; gap:8px }
.stats-tools small { flex:1 1 320px; color:var(--el-text-color-secondary); line-height:1.5 }
.overview { grid-template-columns:minmax(0,2fr) minmax(0,3fr) }
dl { margin:0; grid-column:1/-1; grid-template-columns:repeat(5,minmax(0,1fr)) }
dl div,article { border:1px solid var(--el-border-color-lighter); border-radius:12px; padding:var(--panel-inset,14px); min-width:0 }
dl div { background:var(--el-fill-color-lighter) }
dt { font-size:13px; color:var(--el-text-color-secondary) }
dd { margin:8px 0 0; font-size:20px; color:var(--el-text-color-primary); font-weight:600; font-variant-numeric:tabular-nums }
h3 { margin:0 0 8px; font-size:15px }
.bars { max-height:260px; overflow:auto }
@media(max-width:800px) {
  .stats-filters,.overview { grid-template-columns:minmax(0,1fr) }
  dl { grid-template-columns:repeat(2,minmax(0,1fr)) }
  dl div:first-child { grid-column:1/-1 }
}
</style>
