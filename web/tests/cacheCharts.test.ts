import { enableAutoUnmount, mount } from '@vue/test-utils'
import { h, KeepAlive, nextTick, ref } from 'vue'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { appearance, changeAppearance } from '../src/appearance/useAppearance'
import { chartFallback, palette } from '../src/appearance/palette'
import { motionDisabledKey } from '../src/appearance/motion'
import EChart from '../src/components/EChart.vue'
import CacheCharts from '../src/modules/operations/components/CacheCharts.vue'
import WorkbenchCharts from '../src/modules/collaboration/components/WorkbenchCharts.vue'
import { localeState, t } from '../src/modules/configuration/composables/localeStore'

const init = vi.hoisted(() => vi.fn(() => ({
  on: vi.fn(), setOption: vi.fn(), dispatchAction: vi.fn(), resize: vi.fn(), dispose: vi.fn(),
})))
vi.mock('../src/components/chartEngine', () => ({ init }))

enableAutoUnmount(afterEach)
const disconnect = vi.fn()
let resize: () => void
beforeEach(() => {
  init.mockClear()
  disconnect.mockClear()
  vi.stubGlobal('ResizeObserver', class {
    constructor(callback: () => void) { resize = callback }
    observe() {}
    disconnect = disconnect
  })
  vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockReturnValue(100)
  vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(100)
})

it('omits unavailable task health and shows the empty state without creating an empty chart', async () => {
  const view = mount(WorkbenchCharts, { props: { health:null } })
  expect(view.find('.health-card').exists()).toBe(false)
  await view.setProps({ health:{ total:0, failed:0, succeeded:0, successRate:null } })
  expect(view.get('.health-card').text()).toContain(t('common.noRecords'))
  expect(view.text()).not.toContain('%')
  expect(view.findComponent(EChart).exists()).toBe(false)
  expect(init).not.toHaveBeenCalled()
})
it('uses one round-capped gauge with the server success percentage and localized execution counts', async () => {
  const previousLocale = localeState.code
  const health = { total: 3, succeeded:2, failed:1, successRate:66.67 }
  const view=mount(WorkbenchCharts,{attachTo:document.body,props:{health}})
  try {
    await vi.dynamicImportSettled()
    expect(init).toHaveBeenCalledOnce()
    const ring = init.mock.results[0].value.setOption
    expect(view.get('.health-card header').text()).toContain(t('workbench.sevenDays'))
    expect(view.findAll('.health-body dd').map(n=>n.text())).toEqual(['3','2','1'])
    expect(ring.mock.calls.at(-1)?.[0]).toMatchObject({series:[{
      type:'gauge', axisLine:{roundCap:true,lineStyle:{width:10}},
      progress:{show:true,roundCap:true,width:10}, data:[{value:66.67}],
    }]})
    expect(view.find('.ring').exists()).toBe(false)
    expect(view.get('.health-ring .center strong').text()).toBe('66.67%')
    for (const code of ['zh-CN','en-US']) {
      localeState.code=code
      await nextTick()
      expect(ring.mock.calls.at(-1)?.[0].series[0].data[0].name).toBe(t('workbench.successRate'))
      expect(view.get('.health-body .failed').text()).toBe(t('status.FAILURE'))
    }
    await view.setProps({health:{total:1,succeeded:0,failed:1,successRate:0}})
    expect(view.get('.health-ring .center strong').text()).toBe('0%')
    expect(ring.mock.calls.at(-1)?.[0].series[0].progress.show).toBe(false)
    await view.setProps({health:{total:1,succeeded:1,failed:0,successRate:100}})
    expect(view.get('.health-ring .center strong').text()).toBe('100%')
    expect(ring.mock.calls.at(-1)?.[0].series[0].progress.show).toBe(true)
    await view.setProps({health:{total:1,succeeded:0,failed:0,successRate:null}})
    expect(view.get('.health-ring .center strong').text()).toBe('—')
    expect(ring.mock.calls.at(-1)?.[0].series[0].data).toEqual([])
    await view.setProps({ health:null })
    expect(view.find('.health-card').exists()).toBe(false)
    expect(init.mock.results[0].value.dispose).toHaveBeenCalledOnce()
  } finally {
    view.unmount()
    localeState.code=previousLocale
  }
})

it('uses distinct success and failure tones in the same gauge across all light and dark palettes', async () => {
  const previous = { ...appearance }
  const view = mount(WorkbenchCharts, { attachTo:document.body, props:{
    health:{ total:4, succeeded:3, failed:1, successRate:75 },
  } })
  try {
    await vi.dynamicImportSettled()
    for (const theme of Object.keys(palette) as Array<keyof typeof palette>) {
      for (const mode of ['light','dark'] as const) {
        changeAppearance({theme,mode})
        await nextTick()
        const {series,darkMode} = init.mock.results[0].value.setOption.mock.calls.at(-1)[0]
        expect(darkMode).toBe(mode === 'dark')
        expect(series).toHaveLength(1)
        expect(series[0].type).toBe('gauge')
        const success = series[0].progress.itemStyle.color
        const failure = series[0].axisLine.lineStyle.color[0][1]
        expect(success).toBe(chartFallback[mode].good)
        expect(failure).toBe(chartFallback[mode].bad)
        expect(success).not.toBe(failure)
      }
    }
    expect(init).toHaveBeenCalledOnce()
  } finally {
    view.unmount()
    changeAppearance(previous)
  }
})

it('renders task health in the offline ECharts engine at narrow and wide ring sizes', async () => {
  // 组件测试用真实引擎的 SSR 渲染器校验图形，生产仍按需加载 Canvas。
  const engine = await vi.importActual<typeof import('../src/components/chartEngine')>('../src/components/chartEngine')
  const { use } = await import('echarts/core')
  const { SVGRenderer } = await import('echarts/renderers')
  use(SVGRenderer)
  vi.spyOn(HTMLCanvasElement.prototype,'getContext').mockReturnValue(null)
  const view = mount(WorkbenchCharts, { attachTo:document.body, props:{
    health:{ total:4, succeeded:3, failed:1, successRate:75 },
  } })
  try {
    await vi.dynamicImportSettled()
    const health = init.mock.results[0].value.setOption.mock.calls.at(-1)[0]
    for (const size of [126, 140, 168]) {
      const chart = engine.init(null, undefined, {renderer:'svg',ssr:true,width:size,height:size})
      try {
        chart.setOption({...health,animation:false},{notMerge:true})
        const gauge = chart.renderToSVGString()
        expect(gauge).not.toMatch(/NaN|Infinity|undefined/)
        expect(gauge).toContain(health.series[0].progress.itemStyle.color)
        expect(gauge).toContain(health.series[0].axisLine.lineStyle.color[0][1])
      } finally { chart.dispose() }
    }
  } finally { view.unmount() }
})

it('defers motion, palette and data changes until the cached workbench is active again', async () => {
  const previous = { ...appearance }
  const home = ref(true)
  const disabled = ref(false)
  const health = ref({ total:4, succeeded:2, failed:2, successRate:50 })
  const warn = vi.spyOn(console, 'warn')
  const error = vi.spyOn(console, 'error')
  const root = document.documentElement
  const view = mount({
    render: () => h(KeepAlive, null, {
      default: () => home.value ? h(WorkbenchCharts, { health:health.value }) : null,
    }),
  }, { attachTo:document.body, global:{ provide:{ [motionDisabledKey]: disabled } } })
  try {
    await vi.dynamicImportSettled()
    const chart = init.mock.results[0].value
    const el = view.get('.e-chart').element
    const series = () => chart.setOption.mock.calls.at(-1)[0].series[0]
    expect(series().data[0].value).toBe(50)
    chart.setOption.mockClear()
    chart.resize.mockClear()
    home.value = false
    await nextTick()
    expect(el.isConnected).toBe(false)
    disabled.value = true
    await nextTick()
    changeAppearance({ theme:'sky', mode:previous.mode === 'light' ? 'dark' : 'light' })
    health.value = { total:4, succeeded:3, failed:1, successRate:75 }
    resize()
    await nextTick()
    expect(chart.setOption).not.toHaveBeenCalled()
    expect(chart.resize).not.toHaveBeenCalled()
    expect(chart.dispose).not.toHaveBeenCalled()
    root.style.setProperty('--good', '#123abc')
    root.style.setProperty('--bad', '#345def')
    home.value = true
    await nextTick()
    await nextTick()
    expect(el.isConnected).toBe(true)
    expect(init).toHaveBeenCalledOnce()
    expect(chart.resize).toHaveBeenCalled()
    expect(chart.setOption).toHaveBeenCalledOnce()
    expect(chart.setOption.mock.calls[0][0]).toMatchObject({ animation:false, darkMode:appearance.mode === 'dark' })
    expect(series().data[0].value).toBe(75)
    expect(series().progress.itemStyle.color).toBe('#123abc')
    expect(series().axisLine.lineStyle.color[0][1]).toBe('#345def')
    expect(warn).not.toHaveBeenCalled()
    expect(error).not.toHaveBeenCalled()
  } finally {
    view.unmount()
    root.style.removeProperty('--good')
    root.style.removeProperty('--bad')
    changeAppearance(previous)
  }
})

it('skips detached hosts even when the observer reports positive sizes and recovers on resize', async () => {
  const container = document.createElement('div')
  const view = mount(EChart, { attachTo:container, props:{ option:{} } })
  try {
    await vi.dynamicImportSettled()
    resize()
    expect(init).not.toHaveBeenCalled()
    document.body.append(container)
    resize()
    const chart = init.mock.results[0].value
    container.remove()
    await view.setProps({option:{ animationDuration:10 },highlight:'changed'})
    resize()
    expect(chart.setOption).toHaveBeenCalledOnce()
    expect(chart.resize).not.toHaveBeenCalled()
    expect(chart.dispatchAction).not.toHaveBeenCalled()
    document.body.append(container)
    resize()
    expect(chart.setOption).toHaveBeenCalledTimes(2)
    expect(chart.setOption.mock.calls[1][0].animationDuration).toBe(10)
    expect(chart.dispatchAction).toHaveBeenLastCalledWith({type:'highlight',name:'changed'})
  } finally {
    view.unmount()
    container.remove()
  }
})

it('repaints the same chart from the solid brand palette for all themes and restores animation', async () => {
  const previous = { ...appearance }
  const disabled = ref(false)
  const view = mount(EChart, {
    attachTo:document.body, global:{provide:{[motionDisabledKey]:disabled}},
    props:{option:({accent}) => ({ color:[accent] })},
  })
  try {
    await vi.dynamicImportSettled()
    const chart = init.mock.results[0].value
    for (const theme of Object.keys(palette) as Array<keyof typeof palette>) {
      for (const mode of ['light','dark'] as const) {
        disabled.value = mode === 'dark'
        changeAppearance({theme,mode})
        await nextTick()
        expect(chart.setOption).toHaveBeenLastCalledWith(expect.objectContaining({
          color:[palette[theme][mode][0]],darkMode:mode==='dark',animation:!disabled.value,
        }),{notMerge:true})
      }
    }
    expect(init).toHaveBeenCalledOnce()
  } finally { view.unmount(); changeAppearance(previous) }
})

it('initializes the canvas when visible, resizes, follows theme changes and releases the instance', async () => {
  const width = vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(0)
  const view = mount(EChart, { attachTo:document.body, props: { option: { series: [{ type: 'bar', data: [1] }] } } })
  await vi.dynamicImportSettled()
  expect(init).not.toHaveBeenCalled()
  width.mockReturnValue(200)
  resize()
  expect(init).toHaveBeenCalledWith(view.element, undefined, { renderer: 'canvas' })
  const chart = init.mock.results[0].value
  resize()
  expect(chart.resize).toHaveBeenCalledOnce()
  const previous = { ...appearance }
  try {
    const mode = previous.mode === 'light' ? 'dark' : 'light'
    changeAppearance({ ...previous, mode })
    await nextTick()
    expect(chart.setOption).toHaveBeenLastCalledWith(expect.objectContaining({ darkMode: mode === 'dark' }), { notMerge: true })
  } finally {
    changeAppearance(previous)
    view.unmount()
  }
  expect(init).toHaveBeenCalledOnce()
  expect(disconnect).toHaveBeenCalledOnce()
  expect(chart.dispose).toHaveBeenCalledOnce()
})

it('does not start a canvas if unmounted while loading the chart engine', async () => {
  const view = mount(EChart, { attachTo:document.body, props: { option: {} } })
  view.unmount()
  await vi.dynamicImportSettled()
  expect(init).not.toHaveBeenCalled()
})

const summary = {
  version: '7', mode: 'test', usedMemoryHuman: '1 KiB', usedMemoryBytes: 1024, maxMemoryBytes: 2048,
  memoryUsageRatio: 0.4, memoryFragmentationRatio: 1.27, hitRate: .95, categories: [],
  connectedClients: 1, keyspaceHits: 19, keyspaceMisses: 1, uptimeSeconds: 30, dbSize: 1, namespace: 'sample',
}

it('shows Redis proportions and microseconds from the summary, with keyboard and pointer details', async () => {
  const commandStats = [{ name: 'get', calls: 1, usec: 3 }, { name: 'set', calls: 3, usec: 6, usecPerCall: 2 }]
  const view = mount(CacheCharts, { attachTo:document.body, props: { summary: { ...summary, commandStats } } })
  await vi.dynamicImportSettled()
  expect(init).toHaveBeenCalledTimes(3)
  expect(view.find('.ring').exists()).toBe(false)
  expect(view.findAll('.cache-ring .e-chart')).toHaveLength(2)
  const [memory, hits, pie] = init.mock.results.map(result => result.value)
  expect(memory.setOption.mock.calls[0][0].series[0]).toMatchObject({ type:'gauge', data:[{ value:40 }] })
  expect(hits.setOption.mock.calls[0][0].series[0]).toMatchObject({ type:'gauge', data:[{ value:95 }] })
  expect(pie.setOption.mock.calls[0][0].series[0]).toMatchObject({
    type:'pie', data:[{ name:'set', value:3 }, { name:'get', value:1 }],
  })
  expect(view.text()).toContain('40%')
  expect(view.text()).toContain('95%')
  expect(view.text()).toContain('1.27×')
  const detail = () => view.get('.command-detail').text()
  expect(detail()).toContain('75%')
  expect(detail()).toContain('2 µs')
  await view.findAll('.legend button')[1]!.trigger('focus')
  expect(detail()).toContain('3 µs')
  expect(pie.dispatchAction).toHaveBeenLastCalledWith({ type: 'highlight', name:'get' })
  pie.on.mock.calls.find(([name]:string[]) => name === 'mouseover')[1]({ name:'set' })
  await nextTick()
  expect(detail()).toContain('set')
  expect(pie.dispatchAction).toHaveBeenLastCalledWith({ type: 'highlight', name:'set' })
  expect(commandStats[0]?.name).toBe('get')
  await view.setProps({ summary: { ...summary, commandStats: [] } })
  expect(pie.dispose).toHaveBeenCalledOnce()
})

it('distinguishes missing command totals, zero hit rate, and unlimited memory', () => {
  const view = mount(CacheCharts, { props: { summary: {
    ...summary, maxMemoryBytes: 0, hitRate: 0, commandStats: [{ name: 'empty', calls: 0 }],
  } } })
  expect(view.text()).toContain(t('operations.cache.noCommands'))
  expect(view.text()).toContain(t('operations.cache.unlimited'))
  expect(view.text()).toContain('1.27×')
  expect(view.text()).not.toContain('40%')
  expect(view.text()).toContain('0%')
})
