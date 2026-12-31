<script setup lang="ts">
import { computed } from 'vue'
import { appearance } from '../../../appearance/useAppearance'
import EChart from '../../../components/EChart.vue'
import type { ChartOption, ChartPalette } from '../../../components/chartEngine'
import type { WorkActivityDay, WorkTaskHealth } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { numberLabel, ratioLabel } from '../../operations/model/monitorFormat'

const props = defineProps<{ trend?: WorkActivityDay[] | null; health?: WorkTaskHealth | null }>()
// 暖色主题配蓝线，冷色主题配橙线。图例和画布共用色值。
const contrast = computed(() => ['red', 'amber', 'yellow'].includes(appearance.theme)
  ? (appearance.mode === 'dark' ? '#80b9ff' : '#2563d9')
  : (appearance.mode === 'dark' ? '#ffc085' : '#cb610e'))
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
    grid: { left: 0, right: 4, top: 8, bottom: 0, outerBoundsMode: 'same', outerBoundsContain: 'axisLabel' },
    tooltip: {
      trigger: 'axis', confine: true, renderMode: 'richText', backgroundColor: panel,
      borderColor: border, textStyle: { color: ink }, axisPointer: { lineStyle: { type: 'dashed', color: muted } },
    },
    xAxis: {
      type: 'category', data: dates, boundaryGap: false,
      axisLabel: { color: muted, hideOverlap: true, formatter: (date: string) => date.slice(5).replace('-', '/') },
      axisLine: { lineStyle: { color: border } }, axisTick: { show: false },
    },
    yAxis: {
      type: 'value', minInterval: 1, splitNumber: 4, axisLabel: { color: muted },
      axisLine: { show: false }, axisTick: { show: false },
      splitLine: { lineStyle: { type: 'dashed', width: 1, color: border } },
    },
    series: lines.map(({ name, key, values }) => {
      const color = key === 'logins' ? accent : contrast.value
      return {
        name, type: 'line', smooth: 0.32, smoothMonotone: 'x', data: values,
        symbol: 'circle', symbolSize: 6, lineStyle: { color, width: 2.5 },
        itemStyle: { color, borderColor: panel, borderWidth: 1 }, emphasis: { scale: 1.5 },
        areaStyle: { opacity: 0.22, color: {
          type: 'linear', x: 0, y: 0, x2: 0, y2: 1,
          colorStops: [{ offset: 0, color }, { offset: 1, color: 'transparent' }],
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
  const percent = props.health?.successRate
  const name = t('workbench.successRate')
  return ({ good, bad, border }: ChartPalette): ChartOption => ({
    series: [{
      type: 'gauge', silent: true, radius: '94%', startAngle: 90, endAngle: -270,
      axisLine: { roundCap: true, lineStyle: { width: 12, color: [[1, percent == null || percent === 100 ? border : bad]] } },
      // 0% 时隐藏端帽，避免失败记录上出现成功色圆点。
      progress: { show: percent != null && percent > 0, roundCap: true, width: 12, itemStyle: { color: good } },
      pointer: { show: false }, axisTick: { show: false }, axisLabel: { show: false },
      splitLine: { show: false }, title: { show: false }, detail: { show: false },
      data: percent == null ? [] : [{ name, value: percent }],
    }],
  })
})
</script>

<template>
  <div v-if="trend?.length || health" class="analytics"
    :style="{ '--secondary-series': contrast }">
    <section v-if="trend?.length" class="panel trend-card">
      <header>
        <h2>{{ t('workbench.activityTrend') }}</h2>
        <span class="period">{{ t('workbench.sevenDays') }}</span>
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
        <span class="period">{{ t('workbench.sevenDays') }}</span>
      </header>
      <div v-if="health.total" class="health-body">
        <div class="health-ring">
          <EChart :option="healthOption" aria-hidden="true" />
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
.analytics {
  display:flex; flex-direction:column; gap:var(--gap); min-inline-size:0;
  container:charts / inline-size;
}
section { display:flex; flex-direction:column; gap:var(--gap); padding:var(--panel-inset) }
.trend-card, .health-card:only-child { flex:1 0 auto }
header, .legend { display:flex; flex-wrap:wrap; align-items:center; gap:8px 12px; font-size:12px; color:var(--muted) }
h2 { font-size:15px }
.period { white-space:nowrap }
.legend { margin-inline-start:auto; gap:8px; min-inline-size:0 }
.legend span, dt { display:flex; align-items:center; gap:8px; min-inline-size:0 }
.legend span {
  --series:var(--accent);
  padding:4px 12px; border-radius:2em; color:var(--text);
  background:color-mix(in srgb,var(--series) 8%,var(--panel));
}
.legend .operations { --series:var(--secondary-series) }
.legend strong { color:var(--ink); font-weight:700; font-size:14px }
.legend span::before, dt[class]::before {
  content:''; flex:none; inline-size:.625em; aspect-ratio:1; border-radius:50%; background:var(--series);
}
.trend-body { position:relative; flex:1 0 auto; min-block-size:clamp(12rem,21cqi,18rem) }
.trend-body .e-chart, .health-ring .e-chart { position:absolute; inset:0 }
.health-body, .no-activity { display:flex; flex:1; align-items:center; justify-content:center }
.no-activity { color:var(--muted); padding-block:clamp(2rem,5cqi,4rem); margin:0 }
.health-body { gap:clamp(1rem,6cqi,5rem) }
.health-ring { position:relative; inline-size:min(46%,14rem); aspect-ratio:1; flex:none }
@container charts (min-width: 44rem) {
  .health-card:only-child .health-ring { inline-size:min(36%,20rem) }
}
.center {
  position:absolute; inset:0; display:grid; place-content:center; gap:4px;
  text-align:center; color:var(--muted); font-size:12px; pointer-events:none;
}
.center strong { font-size:clamp(1.25rem,3.5cqi,2rem); line-height:1.2; color:var(--ink); letter-spacing:normal }
dl { flex:1; max-inline-size:22rem; min-inline-size:0; margin:0; color:var(--muted); font-size:13px }
dl > div { display:flex; align-items:center; flex-wrap:wrap; gap:4px 8px; padding-block:8px }
dl > div:first-child { border-block-end:1px solid var(--hair); margin-block-end:4px }
dt.succeeded { --series:var(--good) }
dt.failed { --series:var(--bad) }
dd { font-size:16px; color:var(--ink); font-weight:600; margin-inline-start:auto }
dl > div:first-child dd { font-size:20px; font-weight:700 }
@container charts (max-width: 36rem) {
  .legend { flex-basis:100%; margin-inline-start:0 }
  .legend span { gap:4px; padding-inline:8px }
}
@container charts (max-width: 21rem) {
  .health-body { flex-direction:column }
  .health-ring { inline-size:min(68%,12rem) }
  dl { inline-size:100% }
}
</style>
