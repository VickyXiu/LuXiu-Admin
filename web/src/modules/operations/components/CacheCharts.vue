<script setup lang="ts">
import { computed, ref } from 'vue'
import EChart from '../../../components/EChart.vue'
import type { ChartOption, ChartPalette } from '../../../components/chartEngine'
import { t } from '../../configuration/composables/localeStore'
import { bytes, numberLabel, ratioLabel } from '../model/monitorFormat'

interface CacheReadings {
  usedMemoryHuman?:string | null
  usedMemoryBytes?:number | null
  maxMemoryBytes?:number | null
  memoryUsageRatio?:number | null
  memoryFragmentationRatio?:number | null
  hitRate?:number | null
  keyspaceHits?:number | null
  keyspaceMisses?:number | null
  commandStats?:Array<{ name?:string | null; calls?:number; usec?:number; usecPerCall?:number }> | null
}

const props = defineProps<{ summary: CacheReadings }>()
function gaugeOption(ratio?: number | null) {
  return ({ accent, border }: ChartPalette): ChartOption => ({
    series: [{
      type: 'gauge', silent: true, radius: '94%', startAngle: 225, endAngle: -45,
      axisLine: { roundCap: true, lineStyle: { width: 8, color: [[1, border]] } },
      progress: { show: true, roundCap: true, width: 8, itemStyle: { color: accent } },
      pointer: { show: false }, axisTick: { show: false }, axisLabel: { show: false },
      splitLine: { show: false }, title: { show: false }, detail: { show: false },
      data: ratio == null || ratio < 0 ? [] : [{ value: Math.min(100, ratio * 100) }],
    }],
  })
}
const gauges = computed(() => {
  const s = props.summary
  const used = s.usedMemoryHuman || bytes(s.usedMemoryBytes)
  const capped = (s.maxMemoryBytes ?? 0) > 0
  const fragmentation = s.memoryFragmentationRatio
  return [{
    name: t('operations.cache.memoryRate'),
    ratio: capped ? s.memoryUsageRatio ?? (s.usedMemoryBytes == null ? null : s.usedMemoryBytes / s.maxMemoryBytes!) : null,
    note: t('operations.cache.memory') + ' ' + used + ' · ' + (capped
      ? t('operations.cache.limit', { size: bytes(s.maxMemoryBytes) }) : s.maxMemoryBytes == null ? '—' : t('operations.cache.unlimited')),
    detail: t('operations.cache.fragmentation') + ' ' + (fragmentation == null ? '—' : numberLabel(fragmentation) + '×'),
  }, {
    name: t('operations.cache.rate'), ratio: s.hitRate,
    note: t('operations.cache.hits', { hits: numberLabel(s.keyspaceHits), misses: numberLabel(s.keyspaceMisses) }),
  }].map(gauge => ({ ...gauge, option: gaugeOption(gauge.ratio) }))
})
const hover = ref('')
const focused = ref('')
const commands = computed(() => {
  const sorted = (props.summary.commandStats ?? []).filter(item => item.name && Number(item.calls) > 0)
    .sort((a, b) => b.calls! - a.calls!)
  const total = sorted.reduce((sum, item) => sum + item.calls!, 0)
  return sorted.map((item, index) => {
    const ratio = item.calls! / total
    const average = item.usecPerCall ?? (item.usec == null ? null : item.usec / item.calls!)
    const name = item.name === 'other' ? t('common.other') : item.name!
    const share = ratioLabel(ratio)
    const detail = t('operations.cache.commandDetail', {
      name, count: numberLabel(item.calls), share, average: average == null ? '—' : numberLabel(average) + ' µs',
    })
    const color = index === 0 ? undefined : 'hsl(' + (index * 137 % 360) + ', 60%, 52%)'
    return { name, detail, color, share, calls: item.calls! }
  })
})
const distribution = computed(() => {
  const data = commands.value
  return ({ accent, panel }: ChartPalette): ChartOption => ({
    series: [{
      type: 'pie', radius: ['53%', '85%'], label: { show: false },
      itemStyle: { borderColor: panel, borderWidth: 1 },
      emphasis: { scaleSize: 5 },
      data: data.map(item => ({
        name: item.name, value: item.calls, itemStyle: { color: item.color ?? accent },
      })),
    }],
  })
})
const totalLabel = computed(() => t('operations.cache.calls', {
  count: numberLabel(props.summary.commandStats?.reduce((sum, item) => sum + (item.calls ?? 0), 0)),
}))
const active = computed(() => commands.value.find(item => item.name === (hover.value || focused.value)) ?? commands.value[0])
</script>

<template>
  <div class="cache-charts">
    <section class="panel chart" v-for="gauge in gauges" :key="gauge.name">
      <div class="cache-ring">
        <EChart :option="gauge.option" aria-hidden="true" />
        <strong>{{ ratioLabel(gauge.ratio) }}</strong>
      </div>
      <div>
        <h3>{{ gauge.name }}</h3>
        <p>{{ gauge.note }}</p>
        <p v-if="gauge.detail">{{ gauge.detail }}</p>
      </div>
    </section>
    <section class="panel chart commands">
      <EChart v-if="active" class="distribution" :option="distribution" :highlight="active.name"
        :aria-label="totalLabel" @mouseover="hover = $event.name" @mouseout="hover = ''" @click="focused = $event.name" />
      <div>
        <h3>{{ t('operations.cache.commands') }} <small v-if="active">{{ totalLabel }}</small></h3>
        <template v-if="active">
          <div class="legend" @mouseleave="hover = ''">
            <button v-for="item in commands" :key="item.name" type="button"
              :aria-label="item.detail" :title="item.detail" :class="{ current: item === active }"
              @mouseenter="hover = item.name" @focus="focused = item.name" @blur="focused = ''" @click="focused = item.name">
              <i :style="{ background: item.color ?? 'var(--action)' }"></i><bdi>{{ item.name }}</bdi><span>{{ item.share }}</span>
            </button>
          </div>
          <p class="command-detail">{{ active.detail }}</p>
        </template>
        <p v-else>{{ t('operations.cache.noCommands') }}</p>
      </div>
    </section>
  </div>
</template>

<style scoped>
.cache-charts { display: grid; grid-template-columns: minmax(0,1.3fr) minmax(0,1fr) minmax(0,2fr); gap: 12px; margin-bottom: var(--gap); }
.chart { display: flex; align-items: center; gap: 12px; padding: 12px 12px; margin: 0; overflow-wrap: anywhere; font-variant-numeric: tabular-nums; }
.chart > div:last-child { min-width: 0; flex: 1; }
h3 { font-size: var(--td-font-size-body-medium); }
small { font-size: var(--td-font-size-body-small); font-weight: 400; color: var(--text); margin-inline-start: 4px; }
p { margin: 4px 0 0; font-size: var(--td-font-size-body-small); color: var(--text); }
.cache-ring { width: 88px; height: 88px; display: grid; place-items: center; flex: none; }
.cache-ring > * { grid-area: 1/1; }
strong { font-size: var(--td-font-size-body-small); color: var(--ink); }
.commands { padding-block: 16px; }
.commands > div:last-child { display: grid; gap: 12px; grid-template-columns: minmax(0,1fr); }
.commands p { margin: 0; }
.commands .distribution { width: 100px; height: 100px; flex: none; }
.legend { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(116px,100%),1fr)); gap: 4px; max-height: 64px; overflow-y: auto; }
.legend button { display: flex; align-items: center; text-align: start; gap: 4px; color: var(--text); border-radius: 4px; padding: 4px; min-height: 28px; line-height: 20px; font-size: var(--td-font-size-body-small); }
.legend button:focus-visible { outline-offset: -4px; }
.legend .current { color: var(--ink); background: var(--tint); }
.legend i { width: 8px; height: 8px; flex: none; border-radius: 4px; }
.legend span { margin-inline-start: auto; }
@media (max-width: 1250px) {
  .cache-charts { grid-template-columns: repeat(2, minmax(0,1fr)); }
  .commands { grid-column: 1 / -1; }
}
@media (max-width: 900px) {
  .legend { max-height: none; overflow: visible; }
}
@media (max-width: 620px) {
  .cache-charts { grid-template-columns: minmax(0,1fr); }
  .commands { flex-direction: column; align-items: stretch; }
  .commands .distribution { width: 84px; height: 84px; align-self: center; }
  .legend button { min-height: 32px; }
}
</style>
