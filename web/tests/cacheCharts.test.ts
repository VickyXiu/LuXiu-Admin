import { enableAutoUnmount, mount } from '@vue/test-utils'
import { h, KeepAlive, nextTick, ref } from 'vue'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { appearance, changeAppearance } from '../src/appearance/useAppearance'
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

it('hides unauthorized workbench panels and renders localized empty states without creating empty charts', async () => {
  const view = mount(WorkbenchCharts, { props: { trend: [], health:null } })
  expect(view.find('.analytics').exists()).toBe(false)
  await view.setProps({ trend:[{date:'2026-12-20',logins:0,operations:0}] })
  expect(view.get('.trend-card').text()).toContain(t('common.noRecords'))
  expect(view.find('.health-card').exists()).toBe(false)
  await view.setProps({ trend:null, health:{ total:0, failed:0, succeeded:0, successRate:null } })
  expect(view.find('.trend-card').exists()).toBe(false)
  expect(view.get('.health-card').text()).toContain(t('common.noRecords'))
  expect(view.text()).not.toContain('%')
  expect(init).not.toHaveBeenCalled()
})
it('charts all seven dates, including zero days, and uses the server success percentage without recomputing it', async () => {
  const previousLocale = localeState.code
  const trend = Array.from({length:7},(_,i)=>({date:'2026-12-'+(20+i),logins:i,operations:10-i}))
  const health = { total: 3, succeeded:2, failed:1, successRate:66.67 }
  const view=mount(WorkbenchCharts,{attachTo:document.body,props:{trend,health}})
  try {
    await vi.dynamicImportSettled()
    expect(init).toHaveBeenCalledTimes(2)
    const [lines,ring] = init.mock.results.map(x=>x.value.setOption)
    expect(lines.mock.calls.at(-1)?.[0]).toMatchObject({
      xAxis:{data:trend.map(d=>d.date)},
      series:[{type:'line',data:[0,1,2,3,4,5,6],areaStyle:expect.anything()},{type:'line',data:[10,9,8,7,6,5,4]}],
    })
    expect(ring.mock.calls.at(-1)?.[0]).toMatchObject({series:[{type:'pie',data:[{value:2},{value:1}]}]})
    expect(view.find('.ring').exists()).toBe(false)
    expect(view.get('.health-ring .center strong').text()).toBe('66.67%')
    for (const code of ['zh-CN','en-US']) {
      localeState.code=code
      await nextTick()
      expect(lines.mock.calls.at(-1)?.[0].series[0].name).toBe(t('workbench.logins'))
      expect(ring.mock.calls.at(-1)?.[0].series[0].data[1].name).toBe(t('status.FAILURE'))
    }
    await view.setProps({health:{total:1,succeeded:0,failed:1,successRate:0},trend:null})
    expect(view.get('.health-ring .center strong').text()).toBe('0%')
    expect(view.find('.trend-card').exists()).toBe(false)
    expect(init.mock.results[0].value.dispose).toHaveBeenCalledOnce()
  } finally {
    view.unmount()
    localeState.code=previousLocale
  }
})

it('defers motion, palette and data changes until the cached workbench is active again', async () => {
  const previous = { ...appearance }
  const home = ref(true)
  const disabled = ref(false)
  const logins = ref(1)
  const warn = vi.spyOn(console, 'warn')
  const error = vi.spyOn(console, 'error')
  const root = document.documentElement
  const view = mount({
    render: () => h(KeepAlive, null, {
      default: () => home.value ? h(WorkbenchCharts, {
        trend: [{ date: '2026-12-27', logins: logins.value, operations: 2 }],
      }) : null,
    }),
  }, { attachTo:document.body, global:{ provide:{ [motionDisabledKey]: disabled } } })
  try {
    await vi.dynamicImportSettled()
    const chart = init.mock.results[0].value
    const el = view.get('.e-chart').element
    const series = () => chart.setOption.mock.calls.at(-1)[0].series[0]
    for (const stop of series().areaStyle.color.colorStops) expect(stop.color.trim()).toBeTruthy()
    chart.setOption.mockClear()
    chart.resize.mockClear()
    home.value = false
    await nextTick()
    expect(el.isConnected).toBe(false)
    disabled.value = true
    await nextTick()
    changeAppearance({ theme:'sky', mode:previous.mode === 'light' ? 'dark' : 'light' })
    logins.value = 5
    resize()
    await nextTick()
    expect(chart.setOption).not.toHaveBeenCalled()
    expect(chart.resize).not.toHaveBeenCalled()
    expect(chart.dispose).not.toHaveBeenCalled()
    root.style.setProperty('--accent', '#123abc')
    root.style.setProperty('--panel', '#345def')
    home.value = true
    await nextTick()
    await nextTick()
    expect(el.isConnected).toBe(true)
    expect(init).toHaveBeenCalledOnce()
    expect(chart.resize).toHaveBeenCalled()
    expect(chart.setOption).toHaveBeenCalledOnce()
    expect(chart.setOption.mock.calls[0][0]).toMatchObject({ animation:false, darkMode:appearance.mode === 'dark' })
    expect(series().data).toEqual([5])
    expect(series().areaStyle.color.colorStops.map((s:{color:string})=>s.color)).toEqual(['#123abc','#345def'])
    expect(warn).not.toHaveBeenCalled()
    expect(error).not.toHaveBeenCalled()
  } finally {
    view.unmount()
    root.style.removeProperty('--accent')
    root.style.removeProperty('--panel')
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
