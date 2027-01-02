import { createPinia } from 'pinia'
import { compileStyle, parse } from 'vue/compiler-sfc'
import formCss from 'tdesign-vue-next/es/form/style/index.css?raw'
import paginationCss from 'tdesign-vue-next/es/pagination/style/index.css?raw'
import dictionarySource from '../src/modules/configuration/pages/TenantDictionaryPage.vue?raw'
import chartSource from '../src/modules/operations/components/CacheCharts.vue?raw'
import bundleSource from '../src/modules/configuration/components/BundlePanel.vue?raw'
import CodeSegments from '../src/components/CodeSegments.vue'
import { keepErrorVisible } from '../src/components/nativeField'
import DynamicFormDialog from '../src/components/DynamicFormDialog.vue'
import { ApiError } from '../src/utils/apiClient'
import { Form as TForm, FormItem as TFormItem, Input as TInput } from 'tdesign-vue-next'
import batchSource from '../src/modules/oa/components/BatchApproval.vue?raw'
import fieldsSource from '../src/modules/oa/components/ApprovalFields.vue?raw'
import designerSource from '../src/modules/oa/components/Designer.vue?raw'
import printFrameCss from '../src/modules/reporting/styles/printFrame.css?raw'
import templateSource from '../src/modules/reporting/components/TemplateDesigner.vue?raw'
import previewSource from '../src/modules/devtools/components/CodePreviewDialog.vue?raw'
import progressSource from '../src/modules/oa/components/ApprovalProgress.vue?raw'
import PageHeader from '../src/components/PageHeader.vue'
import InterfaceDocsPage from '../src/modules/operations/pages/InterfaceDocsPage.vue'
import PagedRecords from '../src/components/PagedRecords.vue'
import { openPopup } from './controlQueries'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { DOMWrapper, flushPromises, mount } from '@vue/test-utils'
import { defineComponent, h, KeepAlive, nextTick, ref } from 'vue'
import { Button as TButton, Option as TOption, Pagination as TPagination, Select as TSelect, Tooltip as TTooltip } from 'tdesign-vue-next'
import { RefreshIcon } from 'tdesign-icons-vue-next'
import tokensCss from '../src/assets/styles/tokens.css?raw'
import inputCss from 'tdesign-vue-next/es/input/style/index.css?raw'
import switchCss from 'tdesign-vue-next/es/switch/style/index.css?raw'
import tagCss from 'tdesign-vue-next/es/tag/style/index.css?raw'
import workspaceStyle from '../src/layout/workspace.css?raw'
import selectCss from 'tdesign-vue-next/es/select/style/index.css?raw'
import buttonCss from 'tdesign-vue-next/es/button/style/index.css?raw'
import tableCss from 'tdesign-vue-next/es/table/style/index.css?raw'
import baseCss from '../src/assets/styles/base.css?inline'
import recordsCss from '../src/assets/styles/records.css?raw'
import controlsCss from '../src/assets/styles/controls.css?raw'
import { tableStripeKey } from '../src/hooks/workspaceState'
import { revealPageStart } from '../src/hooks/revealPageStart'
import AdaptiveTable, { RecordColumn } from '../src/components/AdaptiveTable'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import FacetNavigation from '../src/components/FacetNavigation.vue'
import ListPagination from '../src/components/ListPagination.vue'
import ExportDropdown from '../src/components/ExportDropdown.vue'
import dropdownCss from 'tdesign-vue-next/es/dropdown/style/index.css?raw'
import { localeState, t } from '../src/modules/configuration/composables/localeStore'
import { useMediaQuery } from '@vueuse/core'

it('scales card, form, table, pager and dialog spacing together without widening icon gaps', () => {
  const style = document.createElement('style')
  style.textContent = [buttonCss,inputCss,switchCss,tagCss,paginationCss,tableCss,baseCss,recordsCss,workspaceStyle,tokensCss].join('\n')
  document.documentElement.setAttribute('theme-mode', 'light')
  const content = document.createElement('div')
  content.innerHTML = `
    <section class="form-card"><div class="form-grid"><button class="t-button t-button--variant-base"><span class="t-button__text">Save</span></button>
      <div class="t-input"></div><div class="t-switch"></div></div></section>
    <div class="nav-row">Menu</div><div class="crumb">Tools</div><div class="sheet"><span class="sheet-name">Dictionary</span></div>
    <table class="t-table responsive-table"><thead><tr><th>Source</th></tr></thead><tbody><tr><td>
      <span class="table-action-wrap"><button class="t-button table-action"></button></span>
      <div class="tag-line"><span>Gender</span><div class="t-tag t-tag--light-outline menu-type-badge">Enum</div></div>
      <div class="t-tag t-tag--light-outline boolean-tag">No</div>
    </td></tr></tbody></table>
    <div class="pager"><span class="t-pagination__number"></span></div>
    <div class="t-dialog page-dialog"><div class="t-dialog__header"></div><div class="t-dialog__body"></div></div>`
  document.head.append(style)
  document.body.append(content)
  const css = (selector: string) => getComputedStyle(content.querySelector(selector)!)
  try {
    for (const [density, step] of [['COMPACT', -4], ['DEFAULT', 0], ['RELAXED', 4]] as const) {
      document.documentElement.dataset.density = density
      expect(css('.form-card').paddingBlock).toBe(16 + step + 'px')
      expect(css('.form-grid').rowGap).toBe(16 + step + 'px')
      expect(getComputedStyle(document.documentElement).getPropertyValue('--td-comp-size-m').trim()).toBe(32 + step + 'px')
      const root = getComputedStyle(document.documentElement)
      for (const [size, base] of Object.entries({xxs:20,xs:24,s:28,m:32,l:36,xl:40})) {
        expect(root.getPropertyValue('--td-comp-size-'+size).trim()).toBe(base + step + 'px')
      }
      for (const selector of ['th','td']) expect(css(selector).fontSize).toBe(14 + step/4 + 'px')
      expect(css('.nav-row').fontSize).toBe(15 + step/4 + 'px')
      expect(css('.t-dialog__header').fontSize).toBe(16 + step/4 + 'px')
      for (const selector of ['.crumb','.sheet-name','.menu-type-badge','.boolean-tag']) {
        expect(css(selector).fontSize,selector).toBe(13 + step/4 + 'px')
      }
      for (const selector of ['.menu-type-badge','.boolean-tag']) {
        expect(css(selector).minBlockSize).toBe(24 + step + 'px')
        expect(css(selector).paddingInline).toBe(12 + step + 'px')
        expect(css(selector).whiteSpace).toBe('nowrap')
      }
      expect(css('.tag-line').gap).toBe('8px')
      expect(css('.tag-line').flexWrap).toBe('wrap')
      for (const selector of ['.t-input','.t-button--variant-base','.t-pagination__number']) {
        expect(css(selector).height,selector).toBe(32 + step + 'px')
      }
      expect(css('.t-switch').height).toBe(20 + step + 'px')
      expect(css('.sheet').minBlockSize).toBe(32 + step + 'px')
      expect(css('.t-button__text').gap).toBe('4px')
      expect(css('td').paddingTop).toBe(8 + step + 'px')
      expect(css('.table-action').blockSize).toBe(28 + step + 'px')
      expect(css('.pager').paddingBlock).toBe('8px')
      expect(css('.pager').flexWrap).toBe('wrap')
      expect(css('.t-dialog__body').paddingTop).toBe(16 + step + 'px')
    }
  } finally {
    document.documentElement.removeAttribute('theme-mode')
    delete document.documentElement.dataset.density
    style.remove()
    content.remove()
  }
})

it.each(['light','dark'])('uses one TDesign stripe per row including fixed operations in %s mode', async mode => {
  const stripe = ref(false)
  const style = document.createElement('style')
  const panel = mode === 'light' ? '#ffffff' : '#242424'
  const alternate = mode === 'light' ? '#f4f4f4' : '#2e2e2e'
  // jsdom 不解析 color-mix。替换颜色值后验证真实 TDesign 行、固定列和业务单元格的级联。
  const header = mode === 'light' ? '#f7f8fa' : '#2c2c2c'
  style.textContent = ':root { --panel:'+panel+'; --sub:'+header+'; --td-bg-color-secondarycontainer:var(--sub); }' + tableCss +
    recordsCss.replace('color-mix(in srgb,var(--ink) 5%,var(--panel))',alternate)
  document.head.append(style)
  const table = mount(AdaptiveTable, {
    attachTo:document.body, props:{data:[{id:'1'},{id:'2'},{id:'3'}],rowKey:'id'},
    global:{provide:{[tableStripeKey]:stripe}},
    slots:{default:()=>[
      h(RecordColumn,{title:'Name',colKey:'id'}),
      h(RecordColumn,{title:'Manage',colKey:'manage',fixed:'right',className:'operation-column'}),
    ]},
  })
  try {
    await flushPromises()
    // 表格获得可滚动高度时，TDesign 会给 thead 添加粘性表头类。
    table.get('thead').element.classList.add('t-table__header--fixed')
    const headers = () => table.findAll('thead th').map(cell => getComputedStyle(cell.element).backgroundColor)
    const initial = headers()
    expect(initial).toEqual(Array(2).fill(mode === 'light' ? 'rgb(247, 248, 250)' : 'rgb(44, 44, 44)'))
    const colors = () => table.findAll('tbody tr').map(row => {
      const cells = row.findAll('td').map(cell=>getComputedStyle(cell.element).backgroundColor)
      expect(cells).toHaveLength(2)
      expect(cells[0]).toBe(cells[1])
      return getComputedStyle(row.element).backgroundColor
    })
    expect(new Set(colors()).size).toBe(1)
    stripe.value = true
    await nextTick()
    expect(headers()).toEqual(initial)
    const [first,second,third] = colors()
    expect(first).toBe(third)
    expect(first).not.toBe(second)
    stripe.value = false
    await nextTick()
    expect(headers()).toEqual(initial)
    expect(new Set(colors()).size).toBe(1)
  } finally { table.unmount(); style.remove() }
})

it('keeps TDesign leading icons and progress indicators four pixels from the label', async () => {
  const style = document.createElement('style')
  style.textContent = buttonCss + '\n' + tokensCss
  document.head.append(style)
  const control = mount(TButton, {
    attachTo:document.body, slots:{ icon:() => h(RefreshIcon), default:() => 'Reload' },
  })
  try {
    for (const loading of [false, true]) {
      await control.setProps({ loading })
      expect(control.find(loading ? '.t-loading' : '.t-icon').exists()).toBe(true)
      const label = getComputedStyle(control.get('.t-button__text').element)
      expect(label.marginInlineStart).toBe('4px')
      expect(label.gap).toBe('4px')
    }
    for (const loading of [false, true]) {
      await control.setProps({ loading })
      control.element.classList.add('button-stack')
      expect(getComputedStyle(control.element).flexDirection).toBe('column')
      expect(getComputedStyle(control.get('.t-button__text').element).marginInlineStart).toBe('0px')
    }
  } finally {
    control.unmount()
    style.remove()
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
  it.each([390,1920])('保存失败后只滚动所属弹窗，首个错误与输入框同时可见（%ipx）', async width => {
    const view = mount(DynamicFormDialog, {
      attachTo:document.body,
      props:{ open:true, title:'Report', modelValue:{}, fields:[
        { key:'name',label:'Name',required:true },{ key:'code',label:'Code',required:true },
        { key:'status',label:'Status',required:true },
      ] },
      global:{ plugins:[createPinia()], stubs:{ PageDialog:{template:'<section><div class="t-dialog__body"><slot/></div><footer><slot name="footer"/></footer></section>'} } },
    })
    try {
      const body=view.get<HTMLElement>('.t-dialog__body').element
      const fields=view.findAll<HTMLElement>('.field-label')
      position(body,128,560,width)
      const rect=(i:number, offset:number, height:number)=>new DOMRect(0,144+i*108+offset-body.scrollTop,width,height)
      fields.forEach((field,i)=>{ field.element.getBoundingClientRect=()=>rect(i,0,96) })
      const original=HTMLElement.prototype.getBoundingClientRect
      const measure=vi.spyOn(HTMLElement.prototype,'getBoundingClientRect').mockImplementation(function (this:HTMLElement) {
        if (!this.matches('.t-input__extra, .t-form-item-tips, .field-error')) return original.call(this)
        return rect(fields.findIndex(field=>field.element.contains(this)),74,22)
      })
      try {
        const assertRevealed=async (i:number)=>{
          await flushPromises()
          const item=fields[i]
          const hint=item.get('.t-input__extra, .field-error').element.getBoundingClientRect()
          expect(item.element.getBoundingClientRect().top).toBeGreaterThanOrEqual(144)
          expect(hint.bottom).toBeLessThanOrEqual(672)
          expect(item.get('input').element).toBe(document.activeElement)
        }
        for(const scroll of [width===390?991:112,991]) {
          body.scrollTop=scroll
          await view.get('form').trigger('submit')
          await assertRevealed(0)
          expect(view.emitted('submit')).toBeUndefined()
        }
        // CSS 从零高度展开后只修正当前焦点所在字段，其他同步出现的错误不能抢走定位。
        const firstError = fields[0].get('.t-input__extra, .field-error').element
        const lastError = fields[2].get('.t-input__extra, .field-error').element
        firstError.getBoundingClientRect = () => rect(0,534,22)
        lastError.getBoundingClientRect = () => rect(2,534,22)
        keepErrorVisible(lastError)
        expect(body.scrollTop).toBe(0)
        keepErrorVisible(firstError)
        expect(firstError.getBoundingClientRect().bottom).toBe(body.getBoundingClientRect().bottom - 20)
        expect(document.activeElement).toBe(fields[0].get('input').element)
        await view.setProps({modelValue:{name:'R',code:'r',status:1}})
        body.scrollTop=991
        await view.setProps({error:new ApiError(400,{details:{fieldPath:'code'}})})
        await assertRevealed(1)
      } finally { measure.mockRestore() }
    } finally { view.unmount() }
  })

  it.each([['zh-CN',20],['zh-CN',100],['en-US',100]] as const)(
    '分页从手机恢复桌面的首帧不依赖自动量宽（%s，%i 条）', async (language, size) => {
    const previous=localeState.code
    localeState.code=language
    const tick=animationFrames()
    const style=document.createElement('style')
    style.textContent=[selectCss,paginationCss,recordsCss].join('\n')
    document.head.append(style)
    const view=mount(ListPagination,{attachTo:document.body,global:{plugins:[createPinia()]},props:{page:1,size,total:420}})
    try {
      for(const width of [1668,342,1668]) {
        position(view.get<HTMLElement>('.pager').element,600,48,width)
        window.dispatchEvent(new Event('resize'))
        await tick()
        const selector = view.getComponent(TSelect)
        expect(selector.props('autoWidth')).toBe(false)
        expect(getComputedStyle(selector.element).width).toBe('128px')
        const input=selector.get<HTMLInputElement>('input').element
        expect(input.value).toBe(t('table.each',{number:size}))
        expect(input.style.width).toBe('')
        expect(selector.find('.t-input--auto-width').exists()).toBe(false)
        const pager=getComputedStyle(view.get('.t-pagination').element)
        if(width>900) {
          expect(pager.width).toBe('auto')
          expect(pager.flexBasis).toBe('auto')
          expect(pager.flexGrow).toBe('0')
          expect(pager.flexShrink).toBe('1')
        } else {
          expect(pager.display).toBe('contents')
          expect(view.findAll('.t-pagination__btn')).toHaveLength(2)
        }
      }
    } finally { view.unmount(); style.remove(); vi.unstubAllGlobals(); localeState.code=previous }
  })

  it.each(['auth.session_time_apply','/api/v1/audit-logs/login'])('编码 %s 只在完整词段之间加断点，保留原文',value=>{
    const view=mount(CodeSegments,{props:{value}})
    try {
      expect(view.element.textContent).toBe(value)
      const parts = view.element.innerHTML.replace(/<!--.*?-->/g, '').split('<wbr>')
      expect(parts.slice(0,-1)).toEqual(value.match(/[^/._-]*[/._-]/g))
      expect(parts.at(-1)).toBe(value.endsWith('login')?'login':'apply')
    } finally { view.unmount() }
  })

  it('接口分组首次装入时不执行折叠动画，避免多行从相同坐标开始', async () => {
    const frame = animationFrames()
    vi.stubGlobal('matchMedia', () => Object.assign(new EventTarget(), { matches:false }))
    const wrapper = mount(FacetNavigation, {
      props:{title:'Interfaces',modelValue:'',nodes:[],hideSearch:true},
      global:{stubs:{'transition-group':false}}, attachTo:document.body,
    })
    try {
      await wrapper.setProps({nodes:Array.from({length:49},(_,i)=>({id:String(i),name:'Group '+i}))})
      await vi.waitFor(() => expect(wrapper.findAll('[role="treeitem"]')).toHaveLength(49))
      expect(wrapper.find('[class*="tree-row-enter"]').exists()).toBe(false)
      await frame()
      expect(wrapper.find('[class*="tree-row-enter"]').exists()).toBe(false)
    } finally { wrapper.unmount() }
  })

  it('桌面左树按下划线和中点提供换行点，保留完整表名、检索和选择值', async () => {
    vi.stubGlobal('matchMedia', () => Object.assign(new EventTarget(), { matches:false }))
    const id = 'sys_tenant_feature_grant_history'
    const name = id + ' · SysTenantFeatureGrantHistory'
    const view = mount(FacetNavigation, {
      props:{ title:'表名', modelValue:id, nodes:[{id,name}] }, attachTo:document.body,
    })
    try {
      await view.get('.facet-search input').setValue('sys_tenant')
      await flushPromises()
      const item = view.get('.facet-aside [role=treeitem][aria-selected=true]')
      expect(item.element.textContent).toBe(name)
      const parts = item.get('span[dir=auto]').element.innerHTML.replace(/<!--.*?-->/g, '').split('<wbr>')
      expect(parts).toEqual(['sys_', 'tenant_', 'feature_', 'grant_', 'history ·', ' Sys', 'Tenant', 'Feature', 'Grant', 'History'])
      await item.trigger('click')
      expect(view.emitted('choose')).toEqual([[id]])
    } finally { view.unmount() }
  })

  it('本地树按名称、说明与搜索别名匹配拼音，远程检索保留服务端命中项', async () => {
    vi.stubGlobal('matchMedia', () => Object.assign(new EventTarget(), { matches:false }))
    const view = mount(FacetNavigation, {
      props: {
        title:'分类', modelValue:'', nodes:[
          { id:'a', name:'用户管理' }, { id:'b', name:'账户', caption:'用户中心' },
          { id:'c', name:'成员', search:'用户' }, { id:'d', name:'报表目录' },
        ],
      }, attachTo:document.body,
    })
    const visible = () => view.findAll('.facet-aside .t-tree__item:not(.t-tree__item--hidden) [data-id]').map(item => item.attributes('data-id'))
    try {
      for (const query of ['yh', 'YongHu', '用户']) {
        await view.get('.facet-search input').setValue(query)
        await flushPromises()
        await vi.waitFor(() => expect(visible()).toEqual(['a', 'b', 'c']))
      }
      await view.get('[data-id=a]').trigger('click')
      expect(view.emitted('choose')).toEqual([['a']])
      await view.setProps({ remote:true, search:'yh' })
      await vi.waitFor(() => expect(visible()).toEqual(['a', 'b', 'c', 'd']))
      expect(view.get<HTMLInputElement>('.facet-search input').element.value).toBe('yh')
    } finally { view.unmount() }
  })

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
      await flushPromises()
      expect(first.attributes('aria-expanded')).toBe('false')
      await first.trigger('keydown', { key: 'ArrowDown' })
      expect(document.activeElement).toBe(wrapper.get('[data-id=b]').element)
      await frame()
      await frame()
      expect(wrapper.find('.t-tree__item--visible [data-id=a1]').exists()).toBe(false)
    } finally { wrapper.unmount() }
  })

  it('分页目录的页头、末页和标题变化不触发 JS 高度计算，弹层保留自身滚动区', async () => {
    vi.stubGlobal('matchMedia', () => Object.assign(new EventTarget(), { matches:false }))
    const wrapper = mount(FacetNavigation, {
      props:{title:'Tables',modelValue:'',paginated:true,nodes:[{id:'a',name:'Table A'}]},
      slots:{footer:() => h('div',{class:'pager'}, '1/1')}, attachTo:document.body,
    })
    try {
      const box = wrapper.get<HTMLElement>('.facet-box').element
      expect(wrapper.find('.facet-aside .facet-scroll .t-tree').exists()).toBe(true)
      expect(wrapper.get('.facet-paged > footer .pager').text()).toBe('1/1')
      for (const width of [330,280,330]) {
        await wrapper.setProps({selectedName:'Table A',nodes:[]})
        position(box,122,2000,width)
        window.dispatchEvent(new Event('resize'))
        await nextTick()
        expect(box.style.height + box.style.maxHeight).toBe('')
      }
      await wrapper.setProps({paginated:false})
      expect(box.classList.contains('facet-paged')).toBe(false)
    } finally { wrapper.unmount() }
  })

  it('主表与页脚由 CSS 分配剩余高度，嵌入表保持自然流，缓存页激活后重读容器宽度', async () => {
    const visible = ref(true)
    const page = defineComponent({ setup: () => () => h('section',{class:'panel'},[
      h(AdaptiveTable, { data:[] }), h('div',{class:'pager'}, 'Page 1'),
    ]) })
    const wrapper = mount(defineComponent({ setup:() => () => h(KeepAlive, () => visible.value ? h(page) : null) }), {attachTo:document.body})
    try {
      const table = wrapper.get<HTMLElement>('.responsive-table').element
      position(table,115,540,1200)
      window.dispatchEvent(new Event('resize'))
      await nextTick()
      expect(table.classList.contains('record-list')).toBe(false)
      visible.value = false
      await nextTick()
      position(table,210,540,356)
      visible.value = true
      await flushPromises()
      expect(table.classList.contains('record-list')).toBe(true)
      expect(table.style.height + table.style.minHeight).toBe('')
      expect(recordsCss).toMatch(/\.responsive-table:not\(\[data-auto-height\]\)[^{]*\{\s*display:flex; flex-direction:column;/)
      expect(recordsCss).toContain('.t-table__content { flex:1 1 auto; min-block-size:0; }')
      expect(recordsCss).toMatch(/\.page-dialog \.t-dialog__body:has\(> \.responsive-table\)[\s\S]*?flex:0 1 auto;/)
      expect(recordsCss).toMatch(/\.page-dialog \.t-dialog__body \.pager \{\s*flex:none; position:sticky/)
    } finally { wrapper.unmount() }
  })
})

describe('共用选择与容量', () => {
  it('uses the singular only for one record and keeps Chinese totals unchanged', async () => {
    const language = localeState.code
    localeState.code = 'en-US'
    const view = mount(ListPagination, {global:{plugins:[createPinia()]},props:{total:1,page:1,size:20}})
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
    const vm = mount(ListPagination, { global:{plugins:[createPinia()]}, props: {total:85, page:1, size:15, disabled:true}, attachTo:document.body })
    position(vm.element as HTMLElement, 615, 64, 380)
    window.dispatchEvent(new Event('resize'))
    await frame()
    const pages = vm.getComponent(TPagination)
    expect(pages.props('showPageSize')).toBe(true)
    expect(pages.props('showJumper')).toBe(true)
    expect(pages.props('theme')).toBe('simple')
    expect(pages.props('disabled')).toBe(true)
    expect(pages.props('pageSizeOptions')?.map(row => typeof row === 'number' ? row : row.value)).toEqual([15,20,50,100])
    pages.vm.$emit('page-size-change', 20)
    pages.vm.$emit('current-change', 2)
    expect(vm.emitted('size')).toBeUndefined()
    expect(vm.emitted('change')).toBeUndefined()
    await vm.setProps({ disabled:false })
    pages.vm.$emit('page-size-change', 50)
    expect(vm.emitted('size')).toEqual([[50]])
    await vm.setProps({ fixedSize:true })
    expect(pages.props('showPageSize')).toBe(false)
    expect(pages.props('current')).toBe(1)
    vm.unmount()
  })

  it('选择器透传远程多选、禁用、插槽与原始值，RTL 从逻辑起点贴齐', async () => {
    const onChange = vi.fn()
    const fetch = vi.fn()
    const vm = mount(AdaptiveSelect, {
      props:{ modelValue:['2'], multiple:true, remote:true, filterable:true, remoteMethod:fetch, onChange },
      slots:{ default: () => [h(TOption,{ value:'2',label:'第二项' }),h(TOption,{value:'3',label:'禁用项',disabled:true})] },
    })
    const select = vm.getComponent(TSelect)
    expect(select.props('modelValue')).toEqual(['2'])
    expect(select.props('onSearch')).toBe(fetch)
    expect(select.props('multiple')).toBe(true)
    expect(select.props('popupProps')?.overlayStyle).toBeTypeOf('function')
    expect(select.props('options')?.[1]).toMatchObject({ disabled: true })
    select.vm.$emit('change',['2','5'])
    expect(onChange).toHaveBeenCalledWith(['2','5'])
    localeState.direction = 'rtl'
    await nextTick()
    expect(select.props('popupProps')?.placement).toBe('bottom-right')
    vm.unmount()
  })
})

describe('卡片列表与矩阵', () => {
  it.each(['t-table responsive-table','t-table responsive-table record-list'])('%s 空态始终在可读高度内水平与垂直居中', className => {
    const style = document.createElement('style')
    style.textContent = ':root { --td-comp-size-m:32px; }' + tableCss + '\n' + recordsCss
    const table = document.createElement('div')
    table.className = className
    table.innerHTML = '<div class="t-table__empty"><div class="table-empty"></div></div>'
    document.body.append(style, table)
    try {
      const block = getComputedStyle(table.firstElementChild!)
      expect(block.display).toBe('flex')
      expect(block.alignItems).toBe('center')
      expect(block.justifyContent).toBe('center')
      expect(block.minBlockSize).toContain('160px')
      expect(getComputedStyle(table.querySelector('.table-empty')!).textAlign).toBe('center')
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
      expect(wrapper.get('.t-table__empty button').text()).toBe('Retry')
      expect(wrapper.find('.table-empty').exists()).toBe(false)
      expect(wrapper.text()).not.toContain('fallback')
    } finally { wrapper.unmount() }
  })

  it('普通列、勾选列和粘性操作列在悬停或选中时均在实色表面上叠加相同底色', () => {
    const style = document.createElement('style')

    // 选中、悬停时每一列使用同一实色，固定列不会透出滚动内容。
    style.textContent = (tableCss + '\n' + recordsCss).replaceAll(':hover', '.pointer-over')
      .replaceAll('var(--panel)', '#ffffff').replaceAll('var(--action)', '#d1372d')
      .replaceAll('var(--hover)', '#f0f4f8')
    const table = document.createElement('div')
    table.className = 't-table responsive-table'
    table.innerHTML = '<table><tbody><tr>' +
      '<td class="selection-column"><label class="t-checkbox"></label></td>' +
      '<td></td><td class="operation-column"></td></tr></tbody></table>'
    document.body.append(style, table)
    try {
      const row = table.querySelector('tr')!
      const colors = () => Array.from(row.cells, cell => getComputedStyle(cell).backgroundColor)
      table.querySelector('label')!.classList.add('t-is-checked')
      const selected = colors()
      expect(new Set(selected).size).toBe(1)
      expect(selected[0]).not.toBe('rgba(0, 0, 0, 0)')
      row.classList.add('pointer-over')
      expect(colors()).toEqual(Array(3).fill('rgb(240, 244, 248)'))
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
      slots: { default: () => h(RecordColumn, { type: 'multiple', width: 44 }) },
      attachTo: document.body,
    })
    try {
      const resize = async (width: number) => {
        position(wrapper.element as HTMLElement, 100, 200, width)
        window.dispatchEvent(new Event('resize'))
        await frame()
        await frame()
        return ['th', 'td'].map(tag =>
          getComputedStyle(wrapper.get(tag + '.selection-column .t-checkbox').element).minHeight,
        )
      }
      const wide = await resize(900)
      expect(await resize(288)).toEqual(['32px', '32px'])
      const header = wrapper.get('th.selection-column')
      expect(header.attributes('data-select-all')).toBe(t('table.selectAll'))
      expect(getComputedStyle(header.element).minHeight).toBe('48px')
      expect(getComputedStyle(header.get('.t-table__th-cell-inner').element).justifyContent).toBe('flex-start')
      const selection = wrapper.get('td.selection-column').element
      expect(getComputedStyle(selection).minHeight).toBe('36px')
      expect(parseFloat(getComputedStyle(selection).paddingBottom)).toBeGreaterThanOrEqual(1)
      const label = wrapper.get('td.selection-column .t-checkbox').element
      expect(getComputedStyle(label).minWidth).toBe('32px')
      expect(await resize(900)).toEqual(wide)
    } finally {
      wrapper.unmount()
      style.remove()
    }
  })

  it('监控页嵌入表格跟随工作区滚动，桌面不再套用表体限高', async () => {
    const tick = animationFrames()
    vi.stubGlobal('innerWidth',1920)
    vi.stubGlobal('innerHeight',911)
    const view = mount(defineComponent({
      setup: () => () => h('main', {class:'workspace-page','data-workspace-scroll':''}, [
        h('section',{class:'panel'}, [
          h(AdaptiveTable, {'data-auto-height':'',data:[{id:'1',name:'User'}]}, {default:()=>h(RecordColumn,{colKey:'name'})}),
        ]),
      ]),
    }), {attachTo:document.body, global:{plugins:[createPinia()]}})
    try {
      const table = view.get<HTMLElement>('.responsive-table').element
      position(table,636,940,1576)
      window.dispatchEvent(new Event('resize'))
      await tick()
      await tick()
      expect(table.hasAttribute('data-auto-height')).toBe(true)
      expect(table.style.height).toBe('')
      expect(view.get<HTMLElement>('.t-table__content').element.style.maxHeight).toBe('')
    } finally { view.unmount() }
  })

  it('接口文档手机只滚动表体，分组检索与分页在区外，翻页回到表首，桌面恢复分栏', async () => {
    const tick = animationFrames()
    vi.stubGlobal('innerWidth',390)
    vi.stubGlobal('innerHeight',844)
    const media = Object.assign(new EventTarget(), { matches:true, media:'(max-width: 1030px)' })
    vi.stubGlobal('matchMedia',(query:string) => query === media.media ? media : Object.assign(new EventTarget(), {matches:false}))
    const items = Array.from({length:45}, (_,i)=>({method:'GET', path:'/events/'+i, summary:'查看操作日志'}))
    const api = vi.spyOn(await import('../src/utils/apiClient'), 'request').mockResolvedValue([
      {group:'Events',items}, {group:'Audit', items:items.slice(0,6).map((item,i)=>({...item,path:'/audit/'+i}))},
    ])
    const view = mount(defineComponent({
      setup: () => () => h('div',{class:'workspace'},[
        h('header',{class:'workspace-header'}),
        h('div',{class:'workspace-main'},[
          h('div',{class:'workspace-top'}),
          h('main',{class:'content'},h('div',{class:'workspace-page'},h(InterfaceDocsPage))),
        ]),
      ]),
    }),{attachTo:document.body,global:{plugins:[createPinia()],stubs:{PageDialog:true}}})
    const style = document.createElement('style')
    try {
      await flushPromises()
      const layout = view.get('.workspace-page > .interface-docs')
      const table = layout.get<HTMLElement>('.panel > .responsive-table').element
      const pager = layout.get<HTMLElement>('.pager').element
      const body = layout.get<HTMLElement>('.t-table__content').element
      expect(layout.find('.facet-open').exists()).toBe(true)
      expect(table.previousElementSibling?.classList.contains('toolbar')).toBe(true)
      expect(table.nextElementSibling).toBe(pager)
      style.textContent = recordsCss
      document.head.append(style)
      const mobile = Array.from(style.sheet!.cssRules).filter((rule):rule is CSSMediaRule =>
        rule instanceof CSSMediaRule && rule.conditionText.replaceAll(' ', '') === '(max-width:900px)')
      const rules = mobile.flatMap(rule => Array.from(rule.cssRules))
      const frame = rules.find((rule):rule is CSSStyleRule => rule instanceof CSSStyleRule && view.element.matches(rule.selectorText))
      expect(frame?.style.height).toBe('100dvh')
      style.textContent += rules.map(item => item.cssText).join('\n')
      position(table,310,432,358)
      position(pager,742,86,358)
      window.dispatchEvent(new Event('resize'))
      await tick()
      await tick()
      expect(getComputedStyle(view.get('.workspace-main').element).minBlockSize).toBe('0px')
      expect(getComputedStyle(layout.element).gridTemplateRows.replaceAll(' ', '')).toBe('autominmax(0px,1fr)')
      expect(table.classList.contains('record-list')).toBe(true)
      expect(getComputedStyle(table).flexBasis).toBe('0px')
      expect(getComputedStyle(body).overflow).toBe('hidden auto')
      expect(getComputedStyle(pager).flexShrink).toBe('0')
      expect(pager.classList.contains('compact')).toBe(true)
      expect(view.findAll('tbody tr')).toHaveLength(20)
      body.scrollTop = 1800
      view.getComponent(TPagination).vm.$emit('current-change',2)
      await flushPromises()
      expect(body.scrollTop).toBe(0)
      expect(view.get('tbody tr').text()).toContain('/events/20')
      expect(view.get('.workspace-main').element.scrollTop).toBe(0)
      body.scrollTop = 640
      view.getComponent(FacetNavigation).vm.$emit('choose','Audit')
      await flushPromises()
      expect(body.scrollTop).toBe(0)
      expect(view.findAll('tbody tr')).toHaveLength(6)
      expect(view.get('.toolbar').text()).toContain('Audit · 6')
      expect(view.getComponent(ListPagination).props()).toMatchObject({page:1,total:6})
      expect(table.nextElementSibling).toBe(pager)
      expect(getComputedStyle(body).overflow).toBe('hidden auto')
      expect(getComputedStyle(pager).flexShrink).toBe('0')
      style.textContent = recordsCss
      vi.stubGlobal('innerWidth',1920)
      media.matches = false
      media.dispatchEvent(new Event('change'))
      position(table,210,612,1312)
      window.dispatchEvent(new Event('resize'))
      await tick()
      await tick()
      expect(layout.find('.facet-aside .facet-search input').exists()).toBe(true)
      expect(table.classList.contains('record-list')).toBe(false)
      expect(table.nextElementSibling).toBe(pager)
    } finally { view.unmount(); style.remove(); api.mockRestore() }
  })

  it('手机分页列表仅滚动筛选和卡片，收放筛选、翻页与切回桌面时保持分页在区外', async () => {
    const tick = animationFrames()
    vi.stubGlobal('innerWidth', 390)
    vi.stubGlobal('innerHeight', 844)
    vi.stubGlobal('matchMedia', () => Object.assign(new EventTarget(), { matches:false }))
    const scrollBy = vi.fn()
    vi.stubGlobal('scrollBy', scrollBy)
    const items = Array.from({ length:20 }, (_, i) => ({ id:String(i), name:'行 ' + i }))
    const api = vi.spyOn(await import('../src/utils/apiClient'), 'request')
      .mockResolvedValue({ items, total:60, page:1, pageSize:20 })
    const view = mount(defineComponent({
      setup: () => () => h('div', { class:'workspace' }, [
        h('header', { class:'workspace-header' }),
        h('div', { class:'workspace-main' }, [
          h('div', { class:'workspace-top' }),
          h('main', { class:'content' }, h('div', {class:'workspace-page'},
            h(PagedRecords, { path:'/audit/logs', title:'monitor.audit', labels:{name:'common.name'} }, {
              filters:() => Array.from({ length:14 }, (_, i) => h('input', { key:i })),
            }))),
        ]),
      ]),
    }), {attachTo:document.body, global:{plugins:[createPinia()], stubs:{transition:false}}})
    const style = document.createElement('style')
    try {
      await flushPromises()
      const table = view.get<HTMLElement>('.responsive-table').element
      const pager = view.get<HTMLElement>('.pager').element
      const region = view.get<HTMLElement>('[data-scroll-region]').element
      expect(region.contains(table)).toBe(true)
      expect(region.contains(view.get('.toolbar-fold').element)).toBe(true)
      expect(region.nextElementSibling).toBe(pager)
      expect(view.findAll('tbody tr')).toHaveLength(20)
      // jsdom 不解析视口大小，显式应用样式表中的手机规则，检查唯一滚动区及分页占位。
      style.textContent = recordsCss
      document.head.append(style)
      const mobile = Array.from(style.sheet!.cssRules).filter((rule):rule is CSSMediaRule =>
        rule instanceof CSSMediaRule && rule.conditionText.replaceAll(' ', '') === '(max-width:900px)')
      const rules = mobile.flatMap(rule => Array.from(rule.cssRules))
      const frame = rules.find((rule):rule is CSSStyleRule => rule instanceof CSSStyleRule && view.element.matches(rule.selectorText))
      expect(frame?.style.height).toBe('100dvh')
      style.textContent += rules.map(item => item.cssText).join('\n')
      expect(getComputedStyle(view.get('.workspace-main').element).minBlockSize).toBe('0px')
      expect(getComputedStyle(region).overflowX).toBe('hidden')
      expect(getComputedStyle(region).overflowY).toBe('auto')
      expect(getComputedStyle(table.parentElement!).flexShrink).toBe('0')
      expect(getComputedStyle(view.get('.toolbar-fold').element).flexShrink).toBe('0')
      expect(getComputedStyle(region).minBlockSize).toBe('0px')
      expect(getComputedStyle(pager).flexShrink).toBe('0')
      for (const expanded of [true, false, true]) {
        const toggle = view.get('.tools-controls [aria-expanded]')
        if (toggle.attributes('aria-expanded') !== String(expanded)) {
          region.scrollTop = 12000
          await toggle.trigger('click')
          if (expanded) expect(region.scrollTop).toBe(0)
        }
        await tick()
        position(region,263,491,358)
        position(table,expanded ? 838 : 263,12489,348)
        position(pager,754,74,358)
        window.dispatchEvent(new Event('resize'))
        await tick()
        await tick()
        expect(view.get('.toolbar-fold').isVisible()).toBe(expanded)
        expect(table.classList.contains('record-list')).toBe(true)
        expect(table.style.height).toBe('')
        expect(view.get<HTMLElement>('.t-table__content').element.style.maxHeight).toBe('')
        expect(view.findAll('.pager.compact .t-pagination > .t-pagination__btn')).toHaveLength(2)
        expect(view.find('.pager.compact .t-pagination > .t-pagination__jump').exists()).toBe(true)
        region.scrollTop = 900
        position(table, (expanded ? 838 : 263) - 900,12489,348)
        revealPageStart(pager)
        expect(Math.max(0, region.scrollTop)).toBe(expanded ? 567 : 0)
        expect(scrollBy).not.toHaveBeenCalled()
      }
      expect(recordsCss).toMatch(/\.pager\.compact \.t-pagination__btn-prev\s*\{\s*grid-area:2/)
      expect(recordsCss).toMatch(/\.pager\.compact \.t-pagination__btn-next\s*\{\s*grid-area:2/)
      style.textContent = recordsCss
      vi.stubGlobal('innerWidth',1920)
      position(table,244,80,1328)
      window.dispatchEvent(new Event('resize'))
      await tick()
      await tick()
      expect(table.classList.contains('record-list')).toBe(false)
      expect(getComputedStyle(region).overflowY).not.toBe('auto')
    } finally { style.remove(); view.unmount(); api.mockRestore() }
  })

  it('弹窗从桌面切换到 390×844 时按真实筛选与分页高度限制内部表格，再切回宽表', async () => {
    const tick = animationFrames()
    const stub = defineComponent({
      name: 'TPrimaryTable', props: { maxHeight: Number },
      setup: props => () => h('div', { 'data-limit': props.maxHeight }),
    })
    document.body.innerHTML = '<div class="t-dialog page-dialog"><div class="t-dialog__body" style="padding-bottom:16px"></div><div class="t-dialog__footer"></div></div>'
    const dialog = document.querySelector<HTMLElement>('.page-dialog')!
    const body = document.querySelector<HTMLElement>('.t-dialog__body')!
    const wrapper = mount(AdaptiveTable, { props:{data:[]}, attachTo:body, global:{stubs:{TPrimaryTable:stub}} })
    const table = wrapper.element as HTMLElement
    const pager = document.createElement('div')
    pager.className = 'pager'
    table.after(pager)
    for (const width of [1920,390,1920]) {
      const narrow = width === 390
      const viewport = narrow ? 844 : 1080
      const limit = Math.floor(viewport * .84)
      const filters = narrow ? 272 : 88
      const pagerHeight = narrow ? 108 : 48
      const top = Math.floor((viewport-limit)/2)
      const tableWidth = narrow ? 326 : 1288
      const tableTop = top + 56 + filters
      vi.stubGlobal('innerWidth',width)
      vi.stubGlobal('innerHeight',viewport)
      dialog.style.maxHeight = limit + 'px'
      position(dialog,top,limit,tableWidth+32)
      position(body,top+56,limit-108,tableWidth+32)
      position(body.nextElementSibling as HTMLElement,top+limit-52,52,tableWidth+32)
      position(table,tableTop,3224,tableWidth)
      position(pager,tableTop+3224+8,pagerHeight,tableWidth)
      window.dispatchEvent(new Event('resize'))
      await tick()
      await tick()
      expect(table.classList.contains('record-list')).toBe(narrow)
      expect(table.dataset.limit).toBeUndefined()
      expect(table.style.height).toBe('')
      expect(table.style.getPropertyValue('--card-room')).toBe('')
    }
    expect(controlsCss).toContain('max-block-size:min(84dvh')
    expect(recordsCss).toMatch(/\.page-dialog .*?\.pager\s*\{[^}]*position:sticky/)
    wrapper.unmount()
  })

  it('只依据容器宽度切换卡片模式，矩阵保留横滚，任一模式都不写入高度', async () => {
    const frame = animationFrames()
    const stub = defineComponent({
      name: 'TPrimaryTable',
      props: { maxHeight: Number, resizable: Boolean },
      setup: props => () => h('div', { 'data-limit': props.maxHeight, 'data-resizable': props.resizable }),
    })
    const wrapper = mount(AdaptiveTable, {
      props: { data: [] },
      attachTo: document.body,
      global: { stubs: { TPrimaryTable: stub } },
    })
    const root = wrapper.element as HTMLElement
    const resize = async (width: number) => {
      position(root, 435, 6020, width)
      window.dispatchEvent(new Event('resize'))
      await frame()
      await frame()
      expect(root.dataset.resizable).toBe(String(!root.classList.contains('record-list')))
    }
    await resize(900)
    expect(root.dataset.limit).toBeUndefined()
    await resize(288)
    expect(root.classList.contains('record-list')).toBe(true)
    expect(root.dataset.limit).toBeUndefined()
    expect(root.style.getPropertyValue('--card-room')).toBe('')
    await resize(738)
    expect(root.style.getPropertyValue('--card-room')).toBe('')
    expect(root.classList.contains('record-list')).toBe(false)
    expect(root.dataset.limit).toBeUndefined()
    await wrapper.setProps({ 'data-card-below': '1080' } as any)
    await resize(740)
    expect(root.classList.contains('record-list')).toBe(true)
    expect(root.dataset.limit).toBeUndefined()
    await resize(1100)
    expect(root.classList.contains('record-list')).toBe(false)
    root.classList.add('matrix-table')
    await resize(288)
    expect(root.classList.contains('record-list')).toBe(false)
    expect(root.dataset.limit).toBeUndefined()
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
    }), { attachTo: document.body, global:{plugins:[createPinia()]} })
    const table = wrapper.get('div.record-list').element as HTMLElement
    table.getBoundingClientRect = () => new DOMRect(0, table.dataset.selected === 'true' ? -455 : -500, 290, 5800)
    for (const event of ['current-change', 'page-size-change']) {
      selected.value = true
      await nextTick()
      wrapper.getComponent(TPagination).vm.$emit(event, event === 'current-change' ? 2 : 50)
      await nextTick()
      expect(scroll).toHaveBeenLastCalledWith({ top: -508, behavior: 'instant' })
    }
    expect(scroll).toHaveBeenCalledTimes(2)
    wrapper.unmount()
  })

  it('桌面主栏独立滚动时剩余高度稳定，卡片翻页只移动主栏', () => {
    document.body.innerHTML = '<div data-workspace-scroll><header class="workspace-header"></header><main><div class="responsive-table record-list"></div><div class="pager"></div></main></div>'
    const host = document.querySelector<HTMLElement>('[data-workspace-scroll]')!
    const table = host.querySelector<HTMLElement>('.responsive-table')!
    position(host.querySelector('header')!, 0, 60)
    position(table, 150, 3800)
    host.scrollTop = 2400
    position(table, -2250, 3800)
    revealPageStart(host.querySelector<HTMLElement>('.pager')!)
    expect(host.scrollTop).toBe(82)
  })

  it('翻页定位只滚动所属文档或弹窗，宽表横滚位置不变', () => {
    document.body.innerHTML = '<header class="workspace-header"></header><main><div class="panel"><div class="responsive-table record-list"><div class="t-table__content"></div></div></div><div class="pager"></div></main>'
    const table = document.querySelector<HTMLElement>('.responsive-table')!
    const pager = document.querySelector<HTMLElement>('.pager')!
    const main = document.querySelector('main')!
    const scroll = vi.fn()
    vi.stubGlobal('scrollBy', scroll)
    position(document.querySelector('header')!, 0, 104)
    position(table,-5000,5675,307)
    const cards = table.querySelector<HTMLElement>('.t-table__content')!
    cards.scrollTop = 150
    revealPageStart(pager)
    expect(cards.scrollTop).toBe(0)
    expect(scroll).toHaveBeenCalledWith({ top: -5112, behavior: 'instant' })
    main.classList.add('t-dialog__body')
    position(main,67,495)
    main.scrollTop = 5200
    revealPageStart(pager)
    expect(main.scrollTop).toBe(125)
    table.classList.remove('record-list')
    const wrap = table.querySelector<HTMLElement>('.t-table__content')!
    wrap.scrollLeft = 274
    wrap.scrollTop = 115
    revealPageStart(pager)
    expect(wrap.scrollTop).toBe(0)
    expect(wrap.scrollLeft).toBe(274)
    expect(scroll).toHaveBeenCalledOnce()
  })
})

describe('公共控件的实际交互', () => {
  it('导出菜单允许带图标的长标签换行，完整显示并保留导出动作', async () => {
    const style = document.createElement('style')
    style.textContent = dropdownCss + '\n' + controlsCss
    document.head.append(style)
    const label = '导出 Excel · Export the selected report as an Excel spreadsheet'
    const view = mount(ExportDropdown, { attachTo:document.body, props:{excelLabel:label} })
    try {
      await openPopup(view.get('button'), () => !!document.querySelector('.export-menu .t-dropdown__item'))
      const row = document.querySelector<HTMLElement>('.export-menu .t-dropdown__item')!
      const text = row.querySelector<HTMLElement>('.t-dropdown__item-text')!
      expect(text.textContent).toBe(label)
      expect(row.querySelector('svg')).toBeTruthy()
      expect(getComputedStyle(row).maxWidth).toBe('320px')
      expect(getComputedStyle(text).overflowWrap).toBe('anywhere')
      expect(getComputedStyle(text).textOverflow).toBe('clip')
      row.click()
      await nextTick()
      expect(view.emitted('select')).toEqual([['xlsx']])
    } finally { view.unmount(); style.remove() }
  })

  it('弹层内外只按触发器定宽，不会因为旧面板更宽而探出', async () => {
    const view = mount(AdaptiveSelect, { props: { modelValue: 'a', options: [{ value: 'a', label: 'Alpha' }] } })
    try {
      const select = view.getComponent(TSelect)
      const trigger = document.createElement('div')
      const panel = document.createElement('div')
      Object.defineProperty(panel, 'offsetWidth', { value: 500 })
      for (const width of [334, 124, 368]) {
        Object.defineProperty(trigger, 'offsetWidth', { configurable: true, value: width })
        const { overlayStyle, overlayInnerStyle } = select.props('popupProps')!
        for (const style of [overlayStyle, overlayInnerStyle]) {
          expect(typeof style === 'function' && style(trigger, panel)).toEqual({ width: width + 'px', maxWidth: 'calc(100dvw - 16px)' })
        }
      }
      select.vm.$emit('change', 'b')
      await nextTick()
      expect(view.emitted('change')).toEqual([['b']])
      expect(select.props('modelValue')).toBe('a')
    } finally { view.unmount() }
  })

  it('展开后改变宽度时，实际浮层内外仍跟随触发器，无需重开', async () => {
    let width = 332
    const listeners = new Map<Element,() => void>()
    vi.stubGlobal('ResizeObserver', class {
      constructor(private callback: ResizeObserverCallback) {}
      observe(element: Element) {
        listeners.set(element, () => this.callback([{target:element} as ResizeObserverEntry], this as unknown as ResizeObserver))
      }
      unobserve(element: Element) { listeners.delete(element) }
      disconnect() { /* 无浏览器订阅 */ }
    })
    vi.spyOn(HTMLElement.prototype,'offsetWidth','get').mockImplementation(function(this: HTMLElement) {
      return this.closest('.t-select__wrap') ? width : 524
    })
    const view = mount(AdaptiveSelect,{ attachTo:document.body, props:{
      options:[{ label:'杭州澄海文化展览运营中心 · chenghai_expo', value:'a' }], filterable:true,
    } })
    try {
      await openPopup(view.get('input'),() => !!document.querySelector('.adaptive-options .t-select-option'))
      const popup = document.querySelector<HTMLElement>('.adaptive-options')!
      const inner = popup.querySelector<HTMLElement>('.t-popup__content')!
      const trigger = view.getComponent(TSelect).element
      for (width of [332,144,280]) {
        expect(listeners.has(trigger)).toBe(true)
        listeners.get(trigger)!()
        await nextTick()
        await vi.waitFor(() => expect([popup.style.width, inner.style.width]).toEqual([width+'px', width+'px']))
      }
    } finally { view.unmount(); vi.unstubAllGlobals(); vi.restoreAllMocks() }
  })

  it.each([['medium', false], ['large', false], ['large', true]] as const)('触发器 %s 多选=%s 长名称随密度完整换行，字典操作区独立保宽', async (size, multiple) => {
    const style = document.createElement('style')
    const name = '杭州澄海文化展览运营中心 · chenghai_expo'
    style.textContent = selectCss + '\n' + controlsCss + '\n' + tokensCss
    document.documentElement.setAttribute('theme-mode','light')
    document.head.append(style)
    const view = mount(AdaptiveSelect, {
      attachTo: document.body, attrs: { size, id: 'long-option' },
      props: { options: [{ value: 'a', label: name }], filterable: true, multiple },
      slots: { footer: () => h('div', { class: 'dict-quick-actions' }, '管理字典') },
    })
    try {
      const input = view.get('input')
      expect(input.attributes('id')).toBe('long-option')
      expect(view.getComponent(TSelect).props('size')).toBe(size)
      await openPopup(input, () => !!document.querySelector('.adaptive-options .dict-quick-actions'))
      const popup = document.querySelector<HTMLElement>('.adaptive-options:has(.dict-quick-actions)')!
      const inner = popup.querySelector<HTMLElement>('.t-popup__content')!
      for (const node of [popup, inner]) {
        expect(getComputedStyle(node).minInlineSize).toBe('272px')
      }
      const item = popup.querySelector<HTMLElement>('.t-select-option')!
      expect(item.textContent).toBe(name)
      expect(getComputedStyle(item).height).toBe('auto')
      expect(getComputedStyle(item).paddingBlock).toBe('4px')
      for (const [density,font] of [['COMPACT','13px'],['DEFAULT','14px'],['RELAXED','15px']]) {
        document.documentElement.dataset.density=density
        expect(getComputedStyle(item).fontSize).toBe(font)
      }
      document.documentElement.dataset.density='DEFAULT'
      const label = item.querySelector(multiple ? '.t-checkbox__label' : ':scope > span')!
      expect(label.textContent).toBe(name)
      const css = getComputedStyle(label)
      expect(css.whiteSpace).toBe('normal')
      expect(css.overflow).toBe('visible')
      expect(css.textOverflow).toBe('clip')
      expect(css.lineHeight).toBe('21px')
      expect(css.overflowWrap).toBe('anywhere')
    } finally {
      document.documentElement.removeAttribute('theme-mode')
      delete document.documentElement.dataset.density
      view.unmount()
      style.remove()
    }
  })

  it('即使选项尚未加载、名称为空或被撤回，也不拿内部关联号作可见标签', async () => {
    const id = '8672637400123987'
    const view = mount(AdaptiveSelect, { props: { modelValue: id, ariaLabel: '负责人', options: [] } })
    try {
      const field = () => view.get<HTMLInputElement>('input[aria-label="负责人"]').element.value
      expect(field()).toBe('—')
      await view.setProps({ options: [{ value: id, label: '   ' }] })
      expect(field()).toBe('—')
      await view.setProps({ options: [{ value: id, label: '陈林' }] })
      expect(field()).toBe('陈林')
      await view.setProps({ options: [] })
      expect(field()).toBe('—')
      expect(view.emitted('update:modelValue')).toBeUndefined()
      expect(view.getComponent(TSelect).props('modelValue')).toBe(id)
    } finally { view.unmount() }
  })

  it('多选摘要只展示可读名称，允许自建选项时也不回显失效的内部编号', async () => {
    const view = mount(AdaptiveSelect, { props: {
      multiple: true, allowCreate: true, collapseTags: true, collapseTagsTooltip: true,
      modelValue: ['1', '2', '8672637400123987'],
      options: [{ value: '1', label: '陈林' }, { value: '2', label: '李阳' }],
    } })
    try {
      await nextTick()
      expect(view.get('.cursor-help').text()).toBe('+2')
      expect(view.findAllComponents(TTooltip).map(tip => tip.props('content'))).toContain('李阳 / —')
      expect(view.text()).not.toContain('8672637400123987')
      expect(view.emitted('update:modelValue')).toBeUndefined()
    } finally { view.unmount() }
  })

  it.each([false, 0])('选项 %s 保留原始类型，点击菜单只触发一次更新', async value => {
    const view = mount(AdaptiveSelect, {
      attachTo: document.body,
      props: { options: [{ value, label: '否' }, { value: 1, label: '是', disabled: true }], filterable: true },
    })
    try {
      await openPopup(view.get('input'), () => !!document.querySelector('.adaptive-options .t-select-option'))
      const options = new DOMWrapper(document.body).findAll('.adaptive-options .t-select-option')
      await options[1].trigger('click')
      expect(view.emitted('change')).toBeUndefined()
      await options[0].trigger('click')
      expect(view.emitted('update:modelValue')).toEqual([[value]])
      expect(view.emitted('change')).toEqual([[value]])
      await view.setProps({ modelValue: value })
      expect(view.get<HTMLInputElement>('input').element.value).toBe('否')
    } finally { view.unmount() }
  })

  it('真实分页控件前进和跳转均只触发一次，锁定后不再请求翻页', async () => {
    const view = mount(ListPagination, { global:{plugins:[createPinia()]}, props: { total: 200, page: 1, size: 20 } })
    try {
      await view.get('.t-pagination__btn-next').trigger('click')
      expect(view.emitted('change')).toEqual([[2]])
      await view.setProps({ page: 2 })
      const jump = view.get('.t-pagination__jump input')
      await jump.setValue('4')
      await jump.trigger('keydown', { key: 'Enter', code: 'Enter', keyCode: 13 })
      expect(view.emitted('change')).toEqual([[2], [4]])
      await view.setProps({ page: 4, disabled: true })
      await view.get('.t-pagination__btn-next').trigger('click')
      expect(view.emitted('change')).toHaveLength(2)
    } finally { view.unmount() }
  })

  it('表格全选跳过受保护行，翻页清空选择，窄屏仍按列名和插槽展示', async () => {
    const frame = animationFrames()
    const rows = [{ id: '1', name: '可选' }, { id: '2', name: '受保护' }]
    const view = mount(AdaptiveTable, {
      props: { data: rows }, attachTo: document.body,
      slots: { default: () => [
        h(RecordColumn, { type: 'multiple', selectable: (row: typeof rows[number]) => row.id === '1' }),
        h(RecordColumn, { title: '名称', colKey: 'name' }, { default: ({ row }: { row: typeof rows[number] }) => row.name }),
      ] },
    })
    try {
      position(view.element as HTMLElement, 100, 200, 320)
      window.dispatchEvent(new Event('resize'))
      await frame()
      await frame()
      expect(view.classes()).toContain('record-list')
      expect(view.findAll('td[data-label="名称"]').map(cell => cell.text())).toEqual(['可选', '受保护'])
      const checkboxes = view.findAll<HTMLInputElement>('tbody .selection-column input')
      expect(checkboxes.map(box => box.element.disabled)).toEqual([false, true])
      const protectedCell = view.get('tr.t-table__row--disabled > td[data-label="名称"]').element
      const style = document.createElement('style')
      style.textContent = tableCss + '\n' + recordsCss.replaceAll('var(--text)', 'rgb(30, 42, 55)')
      document.head.append(style)
      try {
        expect(getComputedStyle(protectedCell).color).toBe('rgb(30, 42, 55)')
      } finally { style.remove() }
      const all = view.get<HTMLInputElement>('thead .selection-column input')
      expect(all.attributes('aria-label')).toBe(t('table.selectAll'))
      await all.setValue(true)
      expect(view.emitted('selection-change')).toEqual([[[rows[0]]]])
      await view.setProps({ data: [{ id: '3', name: '下一页' }] })
      expect(view.emitted('selection-change')?.at(-1)).toEqual([[]])
      expect(view.get<HTMLInputElement>('tbody .selection-column input').element.checked).toBe(false)
    } finally { view.unmount() }
  })

  it('有副标题时子页签也紧贴标题，按钮保留在公共操作区', () => {
    const view = mount(PageHeader, {
      props: { title: '审批', intro: '需要处理的单据' },
      slots: {
        tabs: () => h('nav', { class: 'page-section-tabs' }, '待办'),
        actions: () => h('span', '刷新'),
      },
    })
    try {
      expect(view.get('h1 + .page-section-tabs + .heading-actions').text()).toBe('刷新')
      expect(view.get('p').text()).toBe('需要处理的单据')
    } finally { view.unmount() }
  })
})

it('给路径输入、帮助文字和错误分配独立行，保留证据区并排按钮', async () => {
  const style = document.createElement('style')
  style.textContent = formCss + '\n' + controlsCss
  document.head.append(style)
  const view = mount(TForm, { attachTo:document.body, props:{data:{}}, slots:{
    default:() => h(TFormItem,{ label:'路径' }, {default:() => [
      h(TInput, {value:'/{businessKey}'}), h('small','以 / 开头，可使用一个 {businessKey} 占位符。'),
      h('p','Hint'), h('div',{class:'field-error'},'Required'), h('div',{class:'list-query-error'},'Retry'),
      h('div',{class:'t-alert'},'Warning'), h(TButton,() => '上传'), h(TButton,() => '签名'),
    ]}),
  } })
  try {
    await nextTick()
    const controls = view.get('.t-form__controls-content')
    const layout = getComputedStyle(controls.element)
    expect(layout.display).toBe('flex')
    expect(layout.flexWrap).toBe('wrap')
    expect(layout.rowGap).toBe('4px')
    const input = getComputedStyle(controls.get('.t-input__wrap').element)
    expect(input.flexBasis).toBe('100%')
    expect(input.width).toBe('100%')
    for (const selector of ['small','p','.t-alert','.field-error','.list-query-error']) {
      const css = getComputedStyle(controls.get(selector).element)
      expect(css.flexBasis).toBe('100%')
      expect(css.flexShrink).toBe('0')
      expect(css.overflowWrap).toBe('anywhere')
    }
    const actions = controls.findAll('button')
    expect(actions).toHaveLength(2)
    for (const action of actions) expect(getComputedStyle(action.element).flexBasis).not.toBe('100%')
  } finally { view.unmount(); style.remove() }
})

it.each([1920, 911, 840, 390])('大弹窗仅在一层滚动并保持页签正文留白 (%ipx)', width => {
  const rules = (sfc:string) => parse(sfc).descriptor.styles[0].content.replace(/:deep\(([^)]+)\)/g,'$1')
  // HiprintFrame 由 iframe + Teleport 构成，iframe 不继承父组件的 scope 标记。
  const scopedTemplate = compileStyle({ id:'data-v-design', filename:'TemplateDesigner.vue', scoped:true,
    source:parse(templateSource).descriptor.styles[0].content })
  expect(scopedTemplate.errors).toEqual([])
  const source = [controlsCss, rules(designerSource), scopedTemplate.code, rules(previewSource), rules(progressSource),
    rules(dictionarySource), rules(chartSource), rules(bundleSource)].join('\n')
  const css = compileStyle({filename:'dialogs.css',source,id:'dialog-test'}).rawResult!.root
  css.walkAtRules('media', rule => {
    const max = rule.params.match(/max-width:\s*(\d+)px/)
    const min = rule.params.match(/width\s*>\s*(\d+)px/)
    if (rule.nodes && ((max && width <= Number(max[1])) || (min && width > Number(min[1])))) rule.replaceWith(...rule.nodes)
    else rule.remove()
  })
  const style = document.createElement('style')
  style.textContent = css.toString()
  document.head.append(style)
  const host = document.createElement('section')
  host.innerHTML = `
    <div class="t-dialog page-dialog oa-designer"><div class="t-dialog__body">
      <div class="designer-workspace"><div class="properties">
        <div class="t-tabs"><div class="t-tabs__header"></div><div class="t-tabs__content"></div></div>
      </div></div>
    </div></div>
    <div class="t-dialog page-dialog template-designer"><div class="t-dialog__body"><form class="designer" data-v-design><div class="designer-settings" data-v-design></div><iframe class="print-frame" data-v-frame></iframe></form></div></div>
    <div class="t-dialog page-dialog code-preview-dialog"><div class="t-dialog__body"><section class="code-preview"><pre></pre></section></div></div>
    <div class="oa-progress"><div class="t-tabs"><div class="t-tabs__content"></div></div></div>
    <div class="directory"><div class="types">${'<div class="type-row">Type</div>'.repeat(81)}</div><div class="pager"></div></div>
    <div class="legend">${'<button>Command</button>'.repeat(24)}</div>
    <span class="translation-value">A long translation to compare across all supported languages.</span>`
  document.body.append(host)
  try {
    const computed = (selector:string) => getComputedStyle(host.querySelector(selector)!)
    for (const body of host.querySelectorAll('.page-dialog > .t-dialog__body')) {
      expect(getComputedStyle(body).overflow).toBe(width > 840 ? 'hidden' : 'auto')
    }
    expect(computed('.properties').overflow).toBe(width > 840 ? 'clip' : 'visible')
    expect(computed('.properties .t-tabs__header').position).not.toBe('sticky')
    const content = computed('.properties .t-tabs__content')
    expect(content.overflow).toBe(width > 840 ? 'auto' : 'visible')
    if (width > 840) {
      // 间距在滚动区之外，表单滚到底时校验文字也不能贴到页签红线。
      const tabs = computed('.properties .t-tabs')
      expect(tabs.display).toBe('grid')
      expect(tabs.gridTemplateRows).toMatch(/auto minmax\(0(?:px)?,\s*1fr\)/)
      expect(tabs.rowGap).toBe('12px')
      expect(content.minHeight).toBe('0px')
      expect(content.paddingBlockEnd).toBe('12px')
    }
    expect(computed('.translation-value').whiteSpace).toBe('pre-wrap')
    expect(computed('.translation-value').overflowWrap).toBe('anywhere')
    if (width <= 900) {
      expect(computed('.types').maxBlockSize).toBe('none')
      expect(computed('.legend').maxHeight).toBe('none')
      for (const selector of ['.types','.legend']) expect(computed(selector).overflow).toBe('visible')
    } else {
      expect(computed('.legend').maxHeight).toBe('64px')
      for (const selector of ['.types','.legend']) expect(computed(selector).overflowY).toBe('auto')
    }
    expect(computed('.designer-workspace').minHeight).toBe('0px')
    expect(computed('.designer-workspace').height).not.toContain('68dvh')
    expect(content.paddingBlockStart).toBe(width > 840 ? '0px' : '12px')
    expect(computed('.oa-progress .t-tabs__content').paddingTop).toBe('12px')
    expect(computed('.oa-progress .t-tabs__content').paddingBottom).toBe(width > 540 ? '16px' : '12px')
    if (width > 840) {
      expect(computed('.oa-designer > .t-dialog__body').display).toBe('flex')
      expect(computed('.designer-workspace').flexGrow).toBe('1')
      expect(computed('.designer-settings').overflow).toBe('auto')
      expect(computed('.designer > .print-frame').flexShrink).toBe('0')
      expect(computed('.designer > .print-frame').flexGrow).toBe('1')
      expect(computed('.designer > .print-frame').height).toBe('auto')
      expect(computed('.designer > .print-frame').minHeight).toBe('0px')
      expect(computed('pre').overflow).toBe('auto')
    }
  } finally { host.remove(); style.remove() }
})

it('把文档内的校验提示和 TDesign 表单错误排进单元格，长消息换行不贴边', async () => {
  const style = document.createElement('style')
  const css = compileStyle({ id:'data-v-fields', filename:'ApprovalFields.vue', scoped:true,
    source:parse(fieldsSource).descriptor.styles[0].content })
  expect(css.errors).toEqual([])
  style.textContent = [formCss, controlsCss, css.code].join('\n')
  document.head.append(style)
  const view = mount(TForm, { attachTo:document.body, props:{data:{subject:''}, 'data-v-fields':''}, slots:{ default:() =>
    h('div',{class:'document-fields','data-v-fields':''}, [
      h(TFormItem,{class:'oa-field','data-v-fields':'', name:'subject', tips:'Enter the subject',
        rules:[{required:true, message:'A subject is required'}]}, () => h(TInput)),
    ]) } })
  try {
    await view.get('form').trigger('submit')
    await flushPromises()
    for (const selector of ['.t-form-item-tips','.t-input__extra']) {
      const rule = getComputedStyle(view.get(selector).element)
      expect(rule.position).toBe('static')
      expect(rule.whiteSpace).toBe('normal')
      expect(rule.overflow).toBe('visible')
      expect(rule.width).toBe('100%')
      expect(rule.paddingBottom).toBe('8px')
    }
  } finally { view.unmount(); style.remove() }
})

it('打印设计器的独立文档同步关闭延迟过渡、动画和滚动动效，并允许恢复', () => {
  const style = document.createElement('style')
  style.textContent = '.print-tool { transition: color 1s 1s; animation: panel-in 1s; scroll-behavior: smooth }' + printFrameCss
  const studio = document.createElement('main')
  studio.id = 'studio'
  const tool = document.createElement('button')
  tool.className = 'print-tool'
  studio.append(tool)
  document.head.append(style)
  document.body.append(studio)
  try {
    document.body.classList.add('motion-off')
    expect(getComputedStyle(tool).transition).toBe('none')
    expect(getComputedStyle(tool).animation).toBe('none')
    expect(getComputedStyle(tool).scrollBehavior).toBe('auto')
    document.body.classList.remove('motion-off')
    expect(getComputedStyle(tool).animationName).toBe('panel-in')
    expect(getComputedStyle(tool).transitionDelay).toBe('1s')
  } finally {
    document.body.classList.remove('motion-off')
    studio.remove()
    style.remove()
  }
})

it('设计态的原生表格把柄移至表头左侧，预览时间优先在空格换行', () => {
  const style = document.createElement('style')
  style.textContent = '.hiprint-printElement-table td {word-break:break-all}' + printFrameCss
  const host = document.createElement('div')
  host.id = 'studio'
  host.innerHTML = `<div id="viewport"><div id="paper"><div class="design">
    <div class="hiprint-printElement-table">
      <div class="hiprint-printElement-table-handle"></div>
      <table><thead><tr><th>节点</th></tr></thead><tbody><tr><td>2026-12-26 20:30:16</td></tr></tbody></table>
    </div>
  </div></div></div>`
  document.head.append(style)
  document.body.append(host)
  try {
    const handle = getComputedStyle(host.querySelector('.hiprint-printElement-table-handle')!)
    expect(handle.cursor).toBe('move')
    expect(handle.left).toBe('auto')
    expect(handle.right).toBe('calc(100% + 4px)')
    expect(getComputedStyle(host.querySelector('#viewport')!).paddingInlineStart).toBe('32px')
    const cell = getComputedStyle(host.querySelector('td')!)
    expect(cell.wordBreak).toBe('normal')
    expect(cell.whiteSpace).toBe('normal')
    expect(cell.overflowWrap).toBe('anywhere')
  } finally { host.remove(); style.remove() }
})

it('打印预览让出分页空间，打印框只占弹窗正文的剩余高度', () => {
  const style = document.createElement('style')
  style.textContent = controlsCss + '\n' + recordsCss
  const host = document.createElement('section')
  host.innerHTML = `<div class="t-dialog page-dialog print-preview-dialog">
    <div class="t-dialog__body"><div class="print-inputs"></div><iframe class="print-frame" data-v-frame></iframe></div>
  </div>`
  document.head.append(style)
  document.body.append(host)
  try {
    const body = host.querySelector('.t-dialog__body')!
    const frame = body.querySelector('iframe')!
    expect(getComputedStyle(body).display).toBe('flex')
    expect(getComputedStyle(body).overflow).toBe('hidden')
    expect(getComputedStyle(body).gap).toBe('12px')
    expect(getComputedStyle(frame).flexGrow).toBe('1')
    expect(getComputedStyle(frame).height).toBe('auto')
    frame.remove()
    expect(getComputedStyle(body).overflow).toBe('auto')
  } finally { host.remove(); style.remove() }
})

it('批量同意的分页保留正常文档流，意见框不重复留出表单底距', () => {
  const css = compileStyle({ id:'data-v-batch', filename:'BatchApproval.vue', scoped:true,
    source:parse(batchSource).descriptor.styles[0].content })
  expect(css.errors).toEqual([])
  const style = document.createElement('style')
  style.textContent = [formCss, controlsCss, recordsCss, css.code].join('\n')
  const host = document.createElement('section')
  host.innerHTML = `<div class="t-dialog page-dialog batch-approval">
    <div class="t-dialog__body"><div class="responsive-table"></div><nav class="pager"></nav>
      <div class="t-form__item batch-comment" data-v-batch></div></div>
    </div>`
  document.head.append(style)
  document.body.append(host)
  try {
    const pager = host.querySelector('.pager')!
    expect(getComputedStyle(pager).position).toBe('static')
    expect(getComputedStyle(host.querySelector('.batch-comment')!).marginBottom).toBe('0px')
    host.firstElementChild!.classList.remove('batch-approval')
    expect(getComputedStyle(pager).position).toBe('sticky')
  } finally { host.remove(); style.remove() }
})
