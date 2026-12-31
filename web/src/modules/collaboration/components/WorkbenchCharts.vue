<script setup lang="ts">
import { computed } from 'vue'
import { appearance } from '../../../appearance/useAppearance'
import EChart from '../../../components/EChart.vue'
import type { ChartOption, ChartPalette } from '../../../components/chartEngine'
import type { WorkActivityDay, WorkTaskHealth } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { numberLabel, ratioLabel } from '../../operations/model/monitorFormat'

const props = defineProps<{ trend?: WorkActivityDay[] | null; health?: WorkTaskHealth | null }>()
// 使用浅蓝主题时将第二组数据切换为橙色，避免两条曲线难以分辨。
const contrast = computed(() => appearance.theme === 'sky'
  ? (appearance.mode === 'dark' ? '#ffb575' : '#b35812')
  : (appearance.mode === 'dark' ? '#71adff' : '#3472d6'))
const trendLines = computed(() => (['logins', 'operations'] as const).map(key => {
  const values = (props.trend ?? []).map(day => day[key] ?? null)
  return {
    key, name: t('workbench.' + key), values,
    total: values.reduce<number>((sum, value) => sum + (value ?? 0), 0),
  }
}))
const hasActivity = computed(() => trendLines.value.some(line => line.total > 0))
const trendOption = computed(() => {
  const lines = trendLines.value
  const dates = props.trend?.map(day => day.date ?? '')
  return ({ accent, border, ink, panel, muted }: ChartPalette): ChartOption => ({
    grid: { left: 6, right: 16, top: 12, bottom: 6 },
    tooltip: {
      trigger: 'axis', confine: true, renderMode: 'richText', backgroundColor: panel,
      borderColor: border, textStyle: { color: ink }, axisPointer: { lineStyle: { color: muted } },
    },
    xAxis: {
      type: 'category', data: dates, boundaryGap: false,
      axisLabel: { color: muted, hideOverlap: true, formatter: (date: string) => date.slice(5).replace('-', '/') },
      axisLine: { lineStyle: { color: border } }, axisTick: { show: false },
    },
    yAxis: {
      type: 'value', minInterval: 1, splitNumber: 4, axisLabel: { color: muted },
      splitLine: { lineStyle: { type: 'dashed', color: border } },
    },
    series: lines.map(({ name, key, values }) => {
      const color = key === 'logins' ? accent : contrast.value
      return {
        name, type: 'line', smooth: 0.25, smoothMonotone: 'x', data: values,
        symbol: 'circle', symbolSize: 6, lineStyle: { width: 2.5 }, itemStyle: { color },
        areaStyle: { opacity: 0.18, color: {
          type: 'linear', x: 0, y: 0, x2: 0, y2: 1,
          colorStops: [{ offset: 0, color }, { offset: 1, color: panel }],
        } },
      }
    }),
  })
})
const counts = computed(() => [
  { key: 'succeeded', name: t('status.SUCCESS'), value: props.health?.succeeded },
  { key: 'failed', name: t('status.FAILURE'), value: props.health?.failed },
])
const rate = computed(() => props.health?.successRate == null ? '—' : ratioLabel(props.health.successRate / 100))
const healthOption = computed(() => {
  const parts = counts.value
  return ({ accent, panel, ink, border }: ChartPalette): ChartOption => ({
    tooltip: { trigger: 'item', renderMode: 'richText', confine: true, backgroundColor: panel, borderColor: border, textStyle: { color: ink } },
    series: [{
      type: 'pie', radius: ['73%', '93%'], label: { show: false }, labelLine: { show: false },
      emphasis: { scaleSize: 3 }, stillShowZeroSum: false,
      data: parts.map(({ key, name, value }) => ({
        name, value, itemStyle: { color: key === 'succeeded' ? accent : contrast.value },
      })),
    }],
  })
})
</script>

<template>
  <div v-if="trend?.length || health" class="analytics" :class="{ paired: trend?.length && health }"
    :style="{ '--secondary-series': contrast }">
    <section v-if="trend?.length" class="panel trend-card">
      <header>
        <h2>{{ t('workbench.activityTrend') }}</h2>
        <span>{{ t('workbench.sevenDays') }}</span>
        <div v-if="hasActivity" class="legend">
          <span v-for="line in trendLines" :key="line.key" :class="line.key">
            {{ line.name }} <strong>{{ numberLabel(line.total) }}</strong>
          </span>
        </div>
      </header>
      <div v-if="hasActivity" class="trend-body">
        <EChart :option="trendOption" :aria-label="t('workbench.activityTrend')" />
      </div>
      <p v-else class="no-activity">{{ t('common.noRecords') }}</p>
    </section>
    <section v-if="health" class="panel health-card">
      <header>
        <h2>{{ t('workbench.taskHealth') }}</h2>
        <span>{{ t('workbench.sevenDays') }}</span>
      </header>
      <div v-if="health.total" class="health-body">
        <div class="health-ring">
          <EChart :option="healthOption" :aria-label="t('workbench.taskHealth')" />
          <div class="center"><strong>{{ rate }}</strong>{{ t('workbench.successRate') }}</div>
        </div>
        <dl>
          <div><dt>{{ t('operations.metrics.count') }}</dt><dd>{{ numberLabel(health.total) }}</dd></div>
          <div v-for="item in counts" :key="item.key">
            <dt :class="item.key">{{ item.name }}</dt><dd>{{ numberLabel(item.value) }}</dd>
          </div>
        </dl>
      </div>
      <p v-else class="no-activity">{{ t('common.noRecords') }}</p>
    </section>
  </div>
</template>

<style scoped>
.analytics { display:grid; align-items:stretch; gap:var(--gap); grid-template-columns:minmax(0,1fr) }
@container workbench (min-width: 840px) {
  .analytics.paired { grid-template-columns:var(--work-columns) }
  .paired .trend-body { flex-grow:1 }
}
section { min-height:0; display:flex; flex-direction:column; gap:var(--gap); padding:var(--panel-inset) }
header, .legend { display:flex; flex-wrap:wrap; align-items:center; gap:8px 12px; font-size:12px; color:var(--muted) }
h2 { font-size:15px }
.legend { margin-inline-start:auto }
.legend span, dt { display:flex; align-items:center; gap:8px; min-width:0 }
.legend strong { color:var(--ink); font-size:14px }
.legend span::before, dt[class]::before { content:''; flex:none; width:8px; height:8px; border-radius:50%; background:var(--accent) }
.legend .operations::before, dt.failed::before { background:var(--secondary-series) }
.trend-body { height:clamp(166px,20vh,216px); min-width:0 }
.health-body, .no-activity { display:flex; flex:1; align-items:center; justify-content:center; gap:var(--panel-inset) }
.no-activity { color:var(--muted); min-height:100px }
.health-ring { position:relative; width:min(48%,168px); aspect-ratio:1; flex:none }
.health-ring .e-chart { position:absolute; inset:0 }
.center { position:absolute; inset:0; display:grid; align-content:center; text-align:center; color:var(--muted); font-size:12px; pointer-events:none }
.center strong { font-size:clamp(17px,2cqi,23px); line-height:1.3; color:var(--ink); letter-spacing:normal}
dl { flex:1; max-width:240px; min-width:0; margin:0; color:var(--muted); font-size:13px }
dl > div { display:flex; align-items:center; flex-wrap:wrap; gap:4px 8px; padding-block:8px }
dl > div:first-child { border-bottom:1px solid var(--hair); margin-bottom:4px }
dd { font-size:16px; color:var(--ink); font-weight:700; margin-inline-start:auto }
</style>
