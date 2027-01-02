<script setup lang="ts">
import TableEmpty from '../../../components/TableEmpty.vue'
import { computed } from 'vue'
import EChart from '../../../components/EChart.vue'
import type { ChartOption, ChartPalette } from '../../../components/chartEngine'
import type { WorkTaskHealth } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { numberLabel, ratioLabel } from '../../operations/model/monitorFormat'

const props = defineProps<{ health?: WorkTaskHealth | null }>()
const counts = computed(() => [
  { key: 'succeeded', name: t('status.SUCCESS'), value: props.health?.succeeded },
  { key: 'failed', name: t('status.FAILURE'), value: props.health?.failed },
])
const rate = computed(() => props.health?.successRate == null ? '—' : ratioLabel(props.health.successRate / 100))
const ringWidth = 10
const healthOption = computed(() => {
  const percent = props.health?.successRate
  const name = t('workbench.successRate')
  return ({ good, bad, border }: ChartPalette): ChartOption => ({
    series: [{
      type: 'gauge', silent: true, radius: '94%', startAngle: 90, endAngle: -270,
      axisLine: { roundCap: true, lineStyle: { width: ringWidth, color: [[1, percent == null || percent === 100 ? border : bad]] } },
      // 0% 时隐藏端帽，避免失败记录上出现成功色圆点。
      progress: { show: percent != null && percent > 0, roundCap: true, width: ringWidth, itemStyle: { color: good } },
      pointer: { show: false }, axisTick: { show: false }, axisLabel: { show: false },
      splitLine: { show: false }, title: { show: false }, detail: { show: false },
      data: percent == null ? [] : [{ name, value: percent }],
    }],
  })
})
</script>

<template>
  <section v-if="health" class="panel health-card">
    <header>
      <h2>{{ t('workbench.taskHealth') }}</h2>
      <span>{{ t('workbench.sevenDays') }}</span>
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
    <TableEmpty v-else />
  </section>
</template>

<style scoped>
.health-card {
  container:health / inline-size;
  display:grid; grid-template-columns:minmax(0,1fr); gap:var(--gap);
  min-inline-size:0; padding:var(--panel-inset);
}
header { display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between; gap:4px 12px }
h2 { font-size:var(--font-emphasis) }
header span { font-size:var(--td-font-size-body-small); color:var(--muted) }
.health-body {
  display:grid; grid-template-columns:clamp(9rem,42cqi,12rem) minmax(0,1fr);
  align-items:center; gap:clamp(.75rem,5cqi,2rem);
}
.health-ring { position:relative; aspect-ratio:1; min-inline-size:0 }
.health-ring .e-chart { position:absolute; inset:0 }
.center {
  position:absolute; inset:0; display:grid; place-content:center; gap:4px;
  text-align:center; color:var(--muted); font-size:var(--td-font-size-body-small); pointer-events:none;
}
.center strong { font-size:clamp(1.2rem,5cqi,1.625rem); line-height:1.2; color:var(--ink); letter-spacing:normal }
dl { min-inline-size:0; margin:0; color:var(--muted); font-size:var(--td-font-size-body-small) }
dl > div { display:flex; align-items:center; flex-wrap:wrap; gap:4px 8px; padding-block:8px }
dl > div:first-child { border-block-end:1px solid var(--hair); margin-block-end:4px }
dt { display:flex; align-items:center; gap:8px; min-inline-size:0 }
dt.succeeded { --series:var(--good) }
dt.failed { --series:var(--bad) }
dt[class]::before {
  content:''; flex:none; inline-size:.625em; aspect-ratio:1; border-radius:50%; background:var(--series);
}
dd { font-size:16px; color:var(--ink); font-weight:600; margin-inline-start:auto }
dl > div:first-child dd { font-size:20px; font-weight:700 }
@container health (max-width: 18rem) {
  .health-body { grid-template-columns:minmax(0,1fr) }
  .health-ring { inline-size:min(100%,10rem); justify-self:center }
}
</style>
