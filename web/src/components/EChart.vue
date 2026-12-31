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

  // 工作台渐变的色标必须是有效颜色，主题样式尚未生效时沿用当前色板。
  const style = getComputedStyle(document.documentElement)
  const color = (key: keyof ChartPalette) => style.getPropertyValue('--' + key).trim()
  const darkMode = appearance.mode === 'dark'
  const palette: ChartPalette = {
    accent: color('accent') || themeColors[appearance.theme][appearance.mode][4],
    good: color('good') || (darkMode ? '#72daba' : '#096e57'),
    bad: color('bad') || (darkMode ? '#ffa6a8' : '#ac1b34'),
    ink: color('ink') || (darkMode ? '#f3f4f6' : '#111827'),
    muted: color('muted') || (darkMode ? '#9aa3b2' : '#525b6a'),
    panel: color('panel') || (darkMode ? '#151820' : '#ffffff'),
    border: color('border') || (darkMode ? '#272c38' : '#e4e7ee'),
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
