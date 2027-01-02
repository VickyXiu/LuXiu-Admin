<script setup lang="ts">
import { nextTick, onActivated, onBeforeUnmount, onDeactivated, onMounted, ref, watch } from 'vue'
import { useResizeObserver } from '@vueuse/core'
import type { ECharts, ECElementEvent } from 'echarts/core'
import type { ChartOption, ChartPalette } from './chartEngine'
import { appearance } from '../appearance/useAppearance'
import { palette as themeColors } from '../appearance/palette'
import { useMotionDisabled } from '../appearance/motion'

const motionDisabled = useMotionDisabled()

const props = defineProps<{
  option: ChartOption | ((palette: ChartPalette) => ChartOption)
  highlight?: string
}>()
const emit = defineEmits<{
  mouseover: [event: ECElementEvent]
  mouseout: [event: ECElementEvent]
  click: [event: ECElementEvent]
}>()
const host = ref<HTMLDivElement>()
let chart: ECharts | undefined
let engine: typeof import('./chartEngine') | undefined
let active = true
let needsRender = true

function highlight(name?: string, previous?: string) {
  if (!active || !host.value?.isConnected) {
    needsRender = true
    return
  }
  if (previous) chart?.dispatchAction({ type: 'downplay', name: previous })
  if (name) chart?.dispatchAction({ type: 'highlight', name })
}
function sync(resize = false) {
  const el = host.value
  // KeepAlive 失活后依然能收到偏好变化、异步加载和 ResizeObserver 回调。
  if (!active || !el?.isConnected || !engine || !el.clientWidth || !el.clientHeight) {
    needsRender = true
    return
  }
  if (!chart) {
    chart = engine.init(el, undefined, { renderer: 'canvas' })
    chart.on('mouseover', event => emit('mouseover', event))
    chart.on('mouseout', event => emit('mouseout', event))
    chart.on('click', event => emit('click', event))
  } else if (resize) chart.resize()
  if (!needsRender) return

  // 主题样式尚未生效时，图表沿用当前色板。
  const style = getComputedStyle(document.documentElement)
  const color = (key: keyof ChartPalette | 'action') => style.getPropertyValue('--' + key).trim()
  const darkMode = appearance.mode === 'dark'
  const palette: ChartPalette = {
    accent: color('action') || themeColors[appearance.theme][appearance.mode][0],
    good: color('good') || (darkMode ? '#72daba' : '#096e57'),
    bad: color('bad') || (darkMode ? '#ffa6a8' : '#ac1b34'),
    ink: color('ink') || (darkMode ? '#f3f4f6' : '#1d2129'),
    muted: color('muted') || (darkMode ? '#b3b3b3' : '#606671'),
    panel: color('panel') || (darkMode ? '#242424' : '#ffffff'),
    border: color('border') || (darkMode ? '#393939' : '#e4e7ee'),
  }
  chart.setOption({
    darkMode,
    textStyle: { color: palette.ink, fontFamily: getComputedStyle(el).fontFamily },
    animationDuration: 240, animationDurationUpdate: 200,
    ...(typeof props.option === 'function' ? props.option(palette) : props.option),
    animation: !motionDisabled.value,
  }, { notMerge: true })
  needsRender = false
  highlight(props.highlight)
}

watch([() => props.option, appearance, motionDisabled], () => {
  needsRender = true
  sync()
}, { deep: true, flush: 'post' })
watch(() => props.highlight, highlight)
onMounted(async () => {
  useResizeObserver(host, () => sync(true))
  engine = await import('./chartEngine')
  sync()
})
onDeactivated(() => {
  active = false
  needsRender = true
})
onActivated(() => {
  if (active) return
  active = true
  void nextTick(() => sync(true))
})
onBeforeUnmount(() => {
  active = false
  chart?.dispose()
  chart = undefined
})
</script>

<template>
  <div ref="host" class="e-chart" role="img"></div>
</template>

<style scoped>
.e-chart { min-width: 0; width: 100%; height: 100%; }
</style>
