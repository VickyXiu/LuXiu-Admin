import { afterEach, describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent, h, KeepAlive, nextTick, ref } from 'vue'
import { ElOption, ElPagination, ElSelect, ElTableColumn } from 'element-plus'
import tableCss from 'element-plus/theme-chalk/el-table.css?raw'
import baseCss from '../src/assets/styles/base.css?inline'
import recordsCss from '../src/assets/styles/records.css?raw'
import { mainListHeight, revealPageStart, viewportRoom, useViewportRoom } from '../src/hooks/useViewportRoom'
import AdaptiveTable, { tableRoom } from '../src/components/AdaptiveTable'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import FacetNavigation from '../src/components/FacetNavigation.vue'
import ListPagination from '../src/components/ListPagination.vue'
import { localeState, t } from '../src/modules/localization/locale'
import { useMediaQuery } from '@vueuse/core'

it('scales card, form, table, pager and dialog spacing together without widening icon gaps', () => {
  const style = document.createElement('style')
  style.textContent = baseCss
  const content = document.createElement('div')
  content.innerHTML = `
    <section class="form-card"><div class="form-grid"><button class="el-button">Save</button></div></section>
    <table class="el-table responsive-table"><tbody><tr><td class="el-table__cell"></td></tr></tbody></table>
    <div class="pager"></div><div class="el-dialog"><div class="el-dialog__body"></div></div>`
  document.head.append(style)
  document.body.append(content)
  const css = (selector: string) => getComputedStyle(content.querySelector(selector)!)
  try {
    for (const [density, step] of [['COMPACT', -2], ['DEFAULT', 0], ['RELAXED', 2]] as const) {
      document.documentElement.dataset.density = density
      expect(css('.form-card').paddingBlock).toBe(12 + step + 'px')
      expect(css('.form-grid').rowGap).toBe(12 + step + 'px')
      expect(css('.el-button').minBlockSize).toBe(35 + step * 2 + 'px')
      expect(css('.el-button').gap).toBe('4px')
      expect(css('td').paddingBlock).toBe(6 + step * 1.5 + 'px')
      expect(css('.pager').paddingBlock).toBe(9 + step + 'px')
      expect(css('.pager').flexWrap).toBe('wrap')
      expect(css('.el-dialog__body').paddingBlock).toBe(16 + step + 'px')
    }
  } finally {
    delete document.documentElement.dataset.density
    style.remove()
    content.remove()
  }
})

it('tracks media changes and releases the VueUse listener on unmount', async () => {
  const media = Object.assign(new EventTarget(), {matches:true})
  const remove = vi.spyOn(media,'removeEventListener')
  vi.stubGlobal('matchMedia', () => media)
  const view = mount(defineComponent({ setup() {
    const small = useMediaQuery('(max-width: 900px)')
    return () => h('span',String(small.value))
  } }))
  await nextTick()
  expect(view.text()).toBe('true')
  media.dispatchEvent(Object.assign(new Event('change'),{matches:false}))
  await nextTick()
  expect(view.text()).toBe('false')
  view.unmount()
  expect(remove).toHaveBeenCalled()
})

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(),
  readPaginationConfiguration: () => ({
    defaultSize: 20, maxSize: 100, sizes: [20, 50, 100], tenantSearchSize: 10, workbenchRecentSize: 5,
  }),
}))

function position(node: HTMLElement, top: number, height: number, width = 640) {
  const rect = new DOMRect(0, top, width, height)
  node.getBoundingClientRect = () => rect
  node.getClientRects = () => [rect] as unknown as DOMRectList
  Object.defineProperty(node, 'offsetHeight', { configurable: true, value: height })
}

function animationFrames() {
  let id = 0
  const callbacks = new Map<number, FrameRequestCallback>()
  vi.stubGlobal('requestAnimationFrame', (next: FrameRequestCallback) => {
    callbacks.set(++id, next)
    return id
  })
  vi.stubGlobal('cancelAnimationFrame', (handle: number) => callbacks.delete(handle))
  return async () => {
    await nextTick()
    const tasks = Array.from(callbacks.values())
    callbacks.clear()
    tasks.forEach(task => task(performance.now()))
    await nextTick()
  }
}

afterEach(() => {
  localeState.direction = 'ltr'
  document.body.replaceChildren()
})

describe('视口和容器自适应', () => {
  it('分类树收起期间方向键跳过仍在退场的子项', async () => {
    const frame = animationFrames()
    vi.stubGlobal('matchMedia', () => Object.assign(new EventTarget(), { matches:false }))
    const wrapper = mount(FacetNavigation, {
      props: {
        title: '分类', modelValue: '', hideSearch: true,
        nodes: [{ id: 'a', name: 'A', children: [{ id: 'a1', name: 'A1' }] }, { id: 'b', name: 'B' }],
      },
      global: { stubs: { 'transition-group': false } },
      attachTo: document.body,
    })
    try {
      wrapper.findAll<HTMLElement>('[role=treeitem]').forEach(({ element }, i) => position(element, i * 32, 32))
      const first = wrapper.get<HTMLButtonElement>('[data-id=a]')
      first.element.focus()
      await first.trigger('keydown', { key: 'ArrowLeft' })
      expect(wrapper.find('.tree-row-leave-active [data-id=a1]').exists()).toBe(true)
      await first.trigger('keydown', { key: 'ArrowDown' })
      expect(document.activeElement).toBe(wrapper.get('[data-id=b]').element)
      await frame()
      await frame()
      expect(wrapper.find('[data-id=a1]').exists()).toBe(false)
    } finally { wrapper.unmount() }
  })

  it('仅桌面工作区主列表填满可用区域，弹层和移动端保持自然高度', () => {
    const host = document.createElement('main')
    host.setAttribute('data-workspace-scroll', '')
    const list = document.createElement('div')
    host.append(list)
    vi.stubGlobal('innerWidth', 1440)
    expect(mainListHeight(list, 611.75)).toBe(611)
    expect(mainListHeight(list, 230)).toBe(320)
    list.setAttribute('data-stacked', '')
    expect(mainListHeight(list, 230)).toBe(230)
    expect(mainListHeight(list, 150)).toBe(208)
    list.removeAttribute('data-stacked')
    for (const container of ['el-dialog']) {
      host.className = container
      expect(mainListHeight(list, 610)).toBeUndefined()
    }
    host.className = ''
    vi.stubGlobal('innerWidth', 900)
    expect(mainListHeight(list, 610)).toBeUndefined()
  })

  it('分页目录加载、补齐标题、末页和缩放都按剩余空间定位，普通分类树仍按内容收缩', async () => {
    const frame = animationFrames()
    vi.stubGlobal('innerHeight', 900)
    vi.stubGlobal('matchMedia', () => Object.assign(new EventTarget(), { matches:false }))
    const wrapper = mount(FacetNavigation, {
      props: { title: '字典类型', modelValue: '21', nodes: [], remote: true, paginated: true, loading: true },
      slots: { footer: () => h('button', '上一页') },
      attachTo: document.body,
    })
    const box = wrapper.get<HTMLElement>('.facet-box').element
    position(box, 170, 177)
    await frame()
    expect(box.style.height).toBe('712px')
    position(box, 196.5, 712)
    const nodes = Array.from({ length: 20 }, (_, i) => ({ id: String(i + 21), name: '类型' + (i + 21) }))
    await wrapper.setProps({ selectedName: '类型21' })
    expect(box.style.height).toBe('685.5px')
    await wrapper.setProps({ loading: false, nodes })
    await frame()
    expect(box.style.height).toBe('685.5px')
    await wrapper.setProps({ nodes: nodes.slice(0, 5) })
    await frame()
    expect(box.style.height).toBe('685.5px')
    vi.stubGlobal('innerHeight', 620)
    window.dispatchEvent(new Event('resize'))
    await frame()
    expect(box.style.height).toBe('405.5px')
    await wrapper.setProps({ paginated: false })
    await frame()
    expect(box.style.height).toBe('')
    expect(box.style.maxHeight).toBe('406px')
    wrapper.unmount()
  })

  it('按实测尺寸扣除换行分页和卡片边距，页面滚动后保持同一容量', () => {
    document.body.innerHTML = '<main><div class="panel"><div id="list"></div></div><div class="pager"></div></main>'
    const root = document.querySelector<HTMLElement>('#list')!
    const panel = root.parentElement!
    const pager = document.querySelector<HTMLElement>('.pager')!
    vi.stubGlobal('innerHeight', 905)
    vi.stubGlobal('visualViewport', { height: 800 })
    panel.style.paddingBottom = '11px'
    position(root, 170, 320)
    position(panel, 155, 347)
    position(pager, 514, 60)
    expect(viewportRoom(root).room).toBe(800 - 170 - 12 - 12 - 60 - 18)
    vi.stubGlobal('scrollY', 130)
    position(root, 40, 320)
    position(panel, 25, 347)
    position(pager, 384, 92)
    expect(viewportRoom(root).room).toBe(800 - 170 - 12 - 12 - 92 - 18)
    expect(tableRoom(1230, 1280, 44, 41)).toBe(1230)
    expect(tableRoom(20, 500, 44, 41)).toBeGreaterThan(44 + 41)
    expect(tableRoom(120, 320, 45, 302)).toBeGreaterThanOrEqual(347)
    expect(tableRoom(498, 690, 42, 734)).toBe(498)
  })

  it('按弹窗可用空间扣除操作底栏和分页，短列表不会锁定容器', () => {
    document.body.innerHTML = `<div class="el-dialog" style="max-height:650px">
      <div class="el-dialog__body" style="padding-bottom:10px"><div id="list"></div><div class="pager"></div></div>
      <div class="el-dialog__footer"></div></div>`
    vi.stubGlobal('innerHeight', 920)
    const root = document.querySelector<HTMLElement>('#list')!
    const box = root.parentElement!
    position(box.parentElement!, 40, 250)
    position(box, 100, 132)
    position(root, 120, 66)
    position(box.lastElementChild as HTMLElement, 188, 34)
    position(box.nextElementSibling as HTMLElement, 232, 58)
    expect(viewportRoom(root).room).toBe(650 - 60 - 10 - 58 - 20 - 36 - 2)
  })

  it('停用缓存页后停止观察并取消排队测量，返回时重新读取插入的分页', async () => {
    const frame = animationFrames()
    const tracked = new Set<Element>()
    vi.stubGlobal('ResizeObserver', class {
      observe(el: Element) { tracked.add(el) }
      unobserve(el: Element) { tracked.delete(el) }
      disconnect() { tracked.clear() }
    })
    const visible = ref(true)
    const measure = vi.fn()
    const Page = defineComponent({
      setup() {
        const table = ref<HTMLElement>()
        useViewportRoom(() => table.value, measure)
        return () => h('main', [h('div', {ref:table})])
      },
    })
    const wrapper = mount(defineComponent({
      setup: () => () => h(KeepAlive, () => visible.value ? h(Page) : null),
    }), { attachTo: document.body })
    const element = wrapper.get('main > div').element as HTMLElement
    position(element, 90, 380)
    await frame()
    expect(measure).toHaveBeenCalledOnce()
    expect(tracked.has(element)).toBe(true)
    window.dispatchEvent(new Event('resize'))
    visible.value = false
    await frame()
    window.dispatchEvent(new Event('resize'))
    await frame()
    expect(tracked.size).toBe(0)
    expect(measure).toHaveBeenCalledOnce()
    const pager = document.createElement('div')
    pager.className = 'pager'
    position(pager, 470, 50)
    element.after(pager)
    visible.value = true
    await frame()
    expect(tracked.has(pager)).toBe(true)
    expect(measure.mock.calls.at(-1)?.[1].room).toBe(window.innerHeight - 90 - 18 - 50)
    wrapper.unmount()
    expect(tracked.size).toBe(0)
  })
})

describe('共用选择与容量', () => {
  it('uses the singular only for one record and keeps Chinese totals unchanged', async () => {
    const language = localeState.code
    localeState.code = 'en-US'
    const view = mount(ListPagination, {props:{total:1,page:1,size:20}})
    try {
      const total = () => view.get('.pager > span').text()
      expect(total()).toBe('1 record')
      await view.setProps({total:0})
      expect(total()).toBe('0 records')
      await view.setProps({total:2})
      expect(total()).toBe('2 records')
      localeState.code = 'zh-CN'
      await view.setProps({total:1})
      expect(total()).toBe('共 1 条')
    } finally {
      view.unmount()
      localeState.code = language
    }
  })
  it('小容器分页不可用时禁用容量、页码及事件，启用后保留非常规容量和固定容量约定', async () => {
    const frame = animationFrames()
    const vm = mount(ListPagination, { props: {total:85, page:1, size:15, disabled:true}, attachTo:document.body })
    position(vm.element as HTMLElement, 615, 64, 380)
    await frame()
    const picker = vm.getComponent(ElSelect)
    const pages = vm.getComponent(ElPagination)
    expect(picker.props('disabled')).toBe(true)
    expect(pages.props('disabled')).toBe(true)
    expect(vm.findAllComponents(ElOption).map(row => row.props('value'))).toEqual([15,20,50,100])
    picker.vm.$emit('change', 20)
    pages.vm.$emit('current-change', 2)
    expect(vm.emitted('size')).toBeUndefined()
    expect(vm.emitted('change')).toBeUndefined()
    await vm.setProps({ disabled:false })
    picker.vm.$emit('change', 50)
    expect(vm.emitted('size')).toEqual([[50]])
    await vm.setProps({ fixedSize:true })
    expect(vm.find('.capacity').exists()).toBe(false)
    expect(pages.props('layout')).toContain('pager')
    vm.unmount()
  })

  it('选择器透传远程多选、禁用、插槽与原始值，RTL 从逻辑起点贴齐', async () => {
    const onChange = vi.fn()
    const fetch = vi.fn()
    const vm = mount(AdaptiveSelect, {
      props:{ modelValue:['2'], multiple:true, remote:true, filterable:true, remoteMethod:fetch, onChange },
      slots:{ default: () => [h(ElOption,{ value:'2',label:'第二项' }),h(ElOption,{value:'3',label:'禁用项',disabled:true})] },
    })
    const select = vm.getComponent(ElSelect)
    expect(select.props('modelValue')).toEqual(['2'])
    expect(select.props('remoteMethod')).toBe(fetch)
    expect(select.props('multiple')).toBe(true)
    expect(select.props('fitInputWidth')).toBe(true)
    expect(vm.findAllComponents(ElOption)[1].props('disabled')).toBe(true)
    select.vm.$emit('change',['2','5'])
    expect(onChange).toHaveBeenCalledWith(['2','5'])
    localeState.direction = 'rtl'
    await nextTick()
    expect(select.props('placement')).toBe('bottom-end')
    vm.unmount()
  })
})

describe('卡片列表与矩阵', () => {
  it.each(['el-table','el-table responsive-table','el-table responsive-table record-list'])('%s 空态始终在可读高度内水平与垂直居中', className => {
    const style = document.createElement('style')
    style.textContent = tableCss + '\n' + recordsCss
    const table = document.createElement('div')
    table.className = className
    table.innerHTML = '<div class="el-table__empty-block"><span class="el-table__empty-text"></span></div>'
    document.body.append(style, table)
    try {
      const block = getComputedStyle(table.firstElementChild!)
      expect(block.display).toBe('flex')
      expect(block.alignItems).toBe('center')
      expect(block.justifyContent).toBe('center')
      expect(block.minBlockSize).toBe('160px')
      expect(getComputedStyle(table.querySelector('.el-table__empty-text')!).textAlign).toBe('center')
    } finally {
      table.remove()
      style.remove()
    }
  })

  it('空态图标跟随默认文案与筛选提示，加载出数据后消失', async () => {
    const wrapper = mount(AdaptiveTable, { props: { data: [] } })
    try {
      expect(wrapper.get('.table-empty').text()).toBe(t('common.noRecords'))
      expect(wrapper.get('.table-empty-icon').attributes('aria-hidden')).toBe('true')
      await wrapper.setProps({ emptyText: t('common.loading') })
      expect(wrapper.get('.table-empty').text()).toBe(t('common.loading'))
      await wrapper.setProps({ data: [{ id: 1 }] })
      expect(wrapper.find('.table-empty').exists()).toBe(false)
    } finally { wrapper.unmount() }
  })

  it('保留自定义空态插槽并优先于 empty-text', () => {
    const wrapper = mount(AdaptiveTable, {
      props: { data: [], emptyText: 'fallback' },
      slots: { empty: () => h('button', 'Retry') },
    })
    try {
      expect(wrapper.get('.el-table__empty-text button').text()).toBe('Retry')
      expect(wrapper.find('.table-empty').exists()).toBe(false)
      expect(wrapper.text()).not.toContain('fallback')
    } finally { wrapper.unmount() }
  })

  it('普通列、勾选列和粘性操作列在悬停或选中时均在实色表面上叠加相同底色', () => {
    const style = document.createElement('style')
    // jsdom 没有真实指针悬停，用同优先级的状态类验证 :hover 和 Element 行类的级联。
    style.textContent = (tableCss + '\n' + recordsCss).replaceAll(':hover', '.pointer-over')
      .replaceAll('var(--panel)', '#ffffff').replaceAll('var(--tint)', 'rgba(200, 50, 0, .25)')
      .replaceAll('var(--hover)', 'rgba(0, 100, 200, .15)')
    const table = document.createElement('div')
    table.className = 'el-table responsive-table el-table--enable-row-hover'
    table.innerHTML = '<table class="el-table__body"><tbody><tr class="el-table__row">' +
      '<td class="el-table__cell el-table-column--selection"><label class="el-checkbox"></label></td>' +
      '<td class="el-table__cell"></td><td class="el-table__cell operation-column"></td></tr></tbody></table>'
    document.body.append(style, table)
    try {
      const row = table.querySelector('tr')!
      function check(color: string) {
        for (const cell of row.cells) {
          const css = getComputedStyle(cell)
          expect(css.backgroundColor).toBe('rgb(255, 255, 255)')
          expect(css.boxShadow).toContain('inset')
          expect(css.boxShadow).toContain(color)
        }
      }
      row.classList.add('current-row')
      check('200, 50, 0')
      row.classList.add('hover-row')
      check('0, 100, 200')
      row.classList.remove('current-row', 'hover-row')
      table.querySelector('label')!.classList.add('is-checked')
      check('200, 50, 0')
      row.classList.add('pointer-over')
      check('0, 100, 200')
    } finally {
      table.remove()
      style.remove()
    }
  })

  it('卡片表头和行的选择格由勾选标签撑高，切回宽表恢复原样', async () => {
    const frame = animationFrames()
    const style = document.createElement('style')
    style.textContent = tableCss + '\n' + recordsCss
    document.body.append(style)
    const wrapper = mount(AdaptiveTable, {
      props: { data: [{ id: 1 }] },
      slots: { default: () => h(ElTableColumn, { type: 'selection', width: 44 }) },
      attachTo: document.body,
    })
    try {
      const resize = async (width: number) => {
        position(wrapper.element as HTMLElement, 100, 200, width)
        window.dispatchEvent(new Event('resize'))
        await frame()
        await frame()
        return ['th', 'td'].map(tag =>
          getComputedStyle(wrapper.get(tag + '.el-table-column--selection > .cell').element).height,
        )
      }
      const wide = await resize(900)
      expect(await resize(288)).toEqual(['auto', 'auto'])
      const selection = wrapper.get('td.el-table-column--selection').element
      expect(parseFloat(getComputedStyle(selection).paddingBottom)).toBeGreaterThanOrEqual(1)
      const label = wrapper.get('td.el-table-column--selection .el-checkbox').element
      expect(getComputedStyle(label).minWidth).toBe('34px')
      expect(await resize(900)).toEqual(wide)
    } finally {
      wrapper.unmount()
      style.remove()
    }
  })

  it('转为卡片后独立限制滚动容器高度，恢复宽表和横向矩阵时继续按容器计算', async () => {
    const frame = animationFrames()
    const stub = defineComponent({
      name: 'ElTable',
      props: { maxHeight: Number },
      setup: props => () => h('div', { 'data-limit': props.maxHeight }),
    })
    const wrapper = mount(AdaptiveTable, {
      props: { data: [] },
      attachTo: document.body,
      global: { stubs: { ElTable: stub } },
    })
    const root = wrapper.element as HTMLElement
    const resize = async (width: number) => {
      position(root, 435, 6020, width)
      window.dispatchEvent(new Event('resize'))
      await frame()
      await frame()
    }
    await resize(900)
    expect(Number(root.dataset.limit)).toBeGreaterThan(0)
    await resize(288)
    expect(root.classList.contains('record-list')).toBe(true)
    expect(root.dataset.limit).toBeUndefined()
    expect(parseFloat(root.style.getPropertyValue('--card-room'))).toBeGreaterThanOrEqual(240)
    await resize(738)
    expect(root.style.getPropertyValue('--card-room')).toBe('')
    expect(root.classList.contains('record-list')).toBe(false)
    expect(Number(root.dataset.limit)).toBeGreaterThan(0)
    root.dataset.cardBelow = '1080'
    await resize(738)
    expect(root.classList.contains('record-list')).toBe(true)
    expect(root.dataset.limit).toBeUndefined()
    await resize(1100)
    expect(root.classList.contains('record-list')).toBe(false)
    root.classList.add('matrix-table')
    await resize(288)
    expect(root.classList.contains('record-list')).toBe(false)
    expect(Number(root.dataset.limit)).toBeGreaterThan(0)
    wrapper.unmount()
  })

  it('窄屏翻页和换容量在清空勾选、工具栏收回后按新布局定位', async () => {
    const scroll = vi.fn()
    vi.stubGlobal('scrollBy', scroll)
    const selected = ref(true)
    const wrapper = mount(defineComponent({
      setup: () => () => h('main', [
        h('div', { class: 'responsive-table record-list', 'data-selected': selected.value }),
        h(ListPagination, {
          total: 56, page: 1, size: 20,
          onChange: () => { selected.value = false },
          onSize: () => { selected.value = false },
        }),
      ]),
    }), { attachTo: document.body })
    const table = wrapper.get('div.record-list').element as HTMLElement
    table.getBoundingClientRect = () => new DOMRect(0, table.dataset.selected === 'true' ? -455 : -500, 290, 5800)
    for (const event of ['current-change', 'size-change']) {
      selected.value = true
      await nextTick()
      wrapper.getComponent(ElPagination).vm.$emit(event, event === 'current-change' ? 2 : 50)
      await nextTick()
      expect(scroll).toHaveBeenLastCalledWith({ top: -508, behavior: 'instant' })
    }
    expect(scroll).toHaveBeenCalledTimes(2)
    wrapper.unmount()
  })

  it('悬浮画布以内边界限制列表高度，视口缩小时仍遵守可见高度', () => {
    document.body.innerHTML = '<div data-workspace-scroll><main><div class="responsive-table"></div></main></div>'
    vi.stubGlobal('innerHeight', 900)
    vi.stubGlobal('visualViewport', { height: 900 })
    const host = document.querySelector<HTMLElement>('[data-workspace-scroll]')!
    const table = host.querySelector<HTMLElement>('.responsive-table')!
    position(host, 10, 880)
    Object.defineProperties(host, { clientTop: { value: 1 }, clientHeight: { value: 878 } })
    position(table, 150, 1400)
    expect(viewportRoom(table)).toMatchObject({ room: 889 - 150 - 18, capacity: 878 - 18 })
    vi.stubGlobal('visualViewport', { height: 720 })
    expect(viewportRoom(table).room).toBe(720 - 150 - 18)
  })

  it('桌面主栏独立滚动时剩余高度稳定，卡片翻页只移动主栏', () => {
    document.body.innerHTML = '<div data-workspace-scroll><header class="workspace-header"></header><main><div class="responsive-table record-list"></div><div class="pager"></div></main></div>'
    const host = document.querySelector<HTMLElement>('[data-workspace-scroll]')!
    const table = host.querySelector<HTMLElement>('.responsive-table')!
    position(host.querySelector('header')!, 0, 60)
    position(table, 150, 3800)
    const initial = viewportRoom(table).room
    host.scrollTop = 2400
    position(table, -2250, 3800)
    expect(viewportRoom(table).room).toBe(initial)
    revealPageStart(host.querySelector<HTMLElement>('.pager')!)
    expect(host.scrollTop).toBe(82)
  })

  it('翻页定位只滚动所属文档或弹窗，宽表横滚位置不变', () => {
    document.body.innerHTML = '<header class="workspace-header"></header><main><div class="panel"><div class="responsive-table record-list"><div class="el-table__body-wrapper"><div class="el-scrollbar__wrap"></div></div></div></div><div class="pager"></div></main>'
    const table = document.querySelector<HTMLElement>('.responsive-table')!
    const pager = document.querySelector<HTMLElement>('.pager')!
    const main = document.querySelector('main')!
    const scroll = vi.fn()
    vi.stubGlobal('scrollBy', scroll)
    position(document.querySelector('header')!, 0, 104)
    position(table,-5000,5675,307)
    const cards = table.querySelector<HTMLElement>('.el-scrollbar__wrap')!
    cards.scrollTop = 150
    revealPageStart(pager)
    expect(cards.scrollTop).toBe(0)
    expect(scroll).toHaveBeenCalledWith({ top: -5112, behavior: 'instant' })
    main.classList.add('el-dialog__body')
    position(main,67,495)
    main.scrollTop = 5200
    revealPageStart(pager)
    expect(main.scrollTop).toBe(125)
    table.classList.remove('record-list')
    const wrap = table.querySelector<HTMLElement>('.el-scrollbar__wrap')!
    wrap.scrollLeft = 274
    wrap.scrollTop = 115
    revealPageStart(pager)
    expect(wrap.scrollTop).toBe(0)
    expect(wrap.scrollLeft).toBe(274)
    expect(scroll).toHaveBeenCalledOnce()
  })
})
