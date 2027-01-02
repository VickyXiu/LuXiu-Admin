import * as dialogs from '../src/components/confirmAction'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { defineComponent, h, KeepAlive } from 'vue'
import { createMemoryHistory, createRouter, RouterView, type Router } from 'vue-router'
import { createPinia } from 'pinia'
import { ConfigProvider, MessagePlugin } from 'tdesign-vue-next'
import { localeState, t } from '../src/modules/configuration/composables/localeStore'
import { setDictionaryDefault, toggleDictionary } from '../src/modules/configuration/api/dictionaryStatus'
import TenantDictionaryPage from '../src/modules/configuration/pages/TenantDictionaryPage.vue'
import { useSessionStore } from '../src/modules/tenancy/composables/sessionStore'
import { useWorkspaceTabs, tabDirty, isPinned, cachePage } from '../src/layout/useWorkspaceTabs'
import WorkspaceTabs from '../src/layout/WorkspaceTabs.vue'
import WorkspacePage from '../src/layout/WorkspacePage.vue'
import { request } from '../src/utils/apiClient'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(),
  request: vi.fn(),
  readPaginationConfiguration: () => ({ defaultSize: 10, maxSize: 100, sizes: [10, 20, 50, 100] }),
}))

const types = Array.from({ length: 25 }, (_, i) => ({
  id: String(i + 1), code: 'D' + (i + 1), status: 1, isTenant: 'Y', name: '类型' + String(i + 1).padStart(2, '0'),
}))
let router: Router
let host: VueWrapper
let workspace: ReturnType<typeof useWorkspaceTabs>
const path = (id: number) => '/dicts/' + id + '/items'
const send = vi.mocked(request) as unknown as ReturnType<typeof vi.fn<(path: string, options?: any) => Promise<any>>>

// 使用真实的页签、路由快照和 KeepAlive。目录和明细接口独立计数，避免重挂载悄悄清掉草稿。
const Host = defineComponent({
  setup() {
    workspace = useWorkspaceTabs(url => ({key:url, path:url, label:'目录 · '+url.split('/')[2], icon:() => h('i'), keepAlive:true}))
    const { tabs, current, navigate, act } = workspace
    return () => h('section', { class:'tabs-host' }, [
      h(ConfigProvider, { globalConfig:{ attach:{ popup:'.tabs-host' } } },
        () => h(WorkspaceTabs, { tabs, active: current.value, onSelect: navigate, onAct: act })),
      ...tabs.map(tab => h(KeepAlive, { key: tab.serial }, {
        default: () => tab === current.value || tab.mounting ? h(WorkspacePage, { tab }) : null,
      })),
    ])
  },
})
const directory = () => host.get<HTMLInputElement>('.facet-search input')
const detail = () => host.get<HTMLInputElement>('.toolbar input[aria-label="输入关键词"]')
const ids = () => host.findAll('.choose').map(node => node.attributes('data-id'))
const selected = () => host.get('.choose[aria-pressed="true"]').attributes('data-id')
const reads = (url: string) => send.mock.calls.filter(([path, options]) => {
  if (path === '/dict-items') return '/dict-types/' + (options as any).query.dictTypeId + '/items' === url
  return path as string === url
}).length

async function click(selector: string) {
  if (selector === '.tab-more') vi.spyOn(host.get(selector).element, 'getBoundingClientRect').mockReturnValue(new DOMRect(900,52,32,32))
  await host.get(selector).trigger('click')
  if (selector === '.tab-more') await vi.advanceTimersByTimeAsync(1)
  await flushPromises()
}
const page = (direction: 'next' | 'prev') => click('.directory .t-pagination__btn-' + direction)
const choose = (id: number) => click('.choose[data-id="' + id + '"]')
const switchTab = (id: number) => click('.sheet-name[title$="· ' + id + '"]')
async function search(term: string) {
  await directory().setValue(term)
  await vi.advanceTimersByTimeAsync(230)
  await flushPromises()
}

beforeEach(async () => {
  vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener() {}, removeEventListener() {} }))
  vi.stubGlobal('ResizeObserver', class { observe() {} unobserve() {} disconnect() {} })
  vi.stubGlobal('scrollTo', vi.fn())
  send.mockReset().mockImplementation(async (url, options = {}) => {
    if (options.method) throw new Error('只读目录用例')
    if (url === '/dict-types') {
      const { keyword, page, pageSize = 10 } = options.query!
      const matches = types.filter(row => row.name.includes(keyword))
      return { pageSize, total: matches.length, items: matches.slice((page - 1) * pageSize, page * pageSize) }
    }
    const id = options.query?.dictTypeId ?? url.split('/')[2]
    if (url !== '/dict-items') return types[Number(id) - 1]
    return { total: 1, items: [{ id, value: 'v' + id, label: '内容' + id, status: 'ENABLED', sortOrder: 1 }] }
  })
  const pinia = createPinia()
  useSessionStore(pinia).current = { userId: '1', tenant: { id: '2' }, permissions: ['dict.view', 'dict.manage'] } as any
  router = createRouter({ history: createMemoryHistory(), routes: [{
    path: '/', component: Host, children: [{
      path: 'dicts', component: TenantDictionaryPage, meta: { permission: 'dict.view' },
    }, {
      path: 'dicts/:id/items', component: TenantDictionaryPage, meta: { title: '字典项', permission: 'dict.view' },
    }],
  }] })
  await router.push(path(1))
  host = mount(RouterView, { attachTo: document.body, global: { plugins: [pinia, router] } })
  await flushPromises()
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
})

afterEach(() => {
  host?.unmount()
  MessagePlugin.closeAll()
  vi.restoreAllMocks()
  vi.useRealTimers()
  vi.unstubAllGlobals()
  document.body.replaceChildren()
})

it('仅激活页签内提供刷新，切签与刷新保留后台页且遵守草稿保护', async () => {
  const refresh = '.sheet.chosen > .sheet-refresh'
  expect(host.findAll('.page-tabs > button, .sheet-menu')).toHaveLength(0)
  expect(host.get(refresh).attributes('title')).toBe(t('common.refresh'))
  expect(host.get(refresh).attributes('aria-label')).toBe(t('common.refresh'))
  const first = workspace.current.value!
  await workspace.navigate(path(2))
  await flushPromises()
  expect(host.findAll('.sheet-refresh')).toHaveLength(1)
  expect(host.find(refresh + ' + .sheet-x').exists()).toBe(true)
  const second = workspace.current.value!
  const guard = { dirty: () => true, pending: () => false }
  second.state.guards.add(guard)
  const confirm = vi.spyOn(dialogs, 'confirmAction').mockRejectedValueOnce('cancel')
    .mockResolvedValueOnce(undefined)
  const bubble = vi.fn()
  host.get('.sheet.chosen').element.addEventListener('click', bubble)
  const button = host.get<HTMLButtonElement>(refresh).element
  button.focus()
  await click(refresh)
  expect(workspace.current.value).toBe(second)
  expect(reads('/dict-types/2/items')).toBe(1)
  await click(refresh)
  expect(bubble).not.toHaveBeenCalled()
  expect(confirm).toHaveBeenCalledTimes(2)
  expect(workspace.current.value).not.toBe(second)
  expect(document.activeElement).toBe(button)
  expect(router.currentRoute.value.path).toBe(path(2))
  expect(reads('/dict-types/2/items')).toBe(2)
  expect(workspace.tabs[0]).toBe(first)
  await switchTab(1)
  expect(host.get('.sheet.chosen .sheet-name').attributes('title')).toContain('· 1')
  expect(host.find('.sheet:not(.chosen) .sheet-refresh').exists()).toBe(false)
})

it('后台页签支持键盘、右键与长按菜单，滑动时不误触', async () => {
  await workspace.navigate(path(2))
  await flushPromises()
  const name = host.get<HTMLButtonElement>('.sheet:not(.chosen) .sheet-name')
  const menu = () => Array.from(document.querySelectorAll<HTMLButtonElement>('.tab-context-menu [role=menuitem]'))
  await name.trigger('keydown', { key: 'F10', shiftKey: true })
  await flushPromises()
  expect(menu()).toHaveLength(8)
  expect(document.activeElement).toBe(menu()[0])
  menu()[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
  await flushPromises()
  expect(document.activeElement).toBe(name.element)
  const touch = { pointerType: 'touch', clientX: 30, clientY: 50 }
  await name.trigger('pointerdown', touch)
  await name.trigger('pointermove', { ...touch, clientX: 60 })
  await vi.advanceTimersByTimeAsync(550)
  expect(menu()).toHaveLength(0)
  await name.trigger('pointerdown', touch)
  await vi.advanceTimersByTimeAsync(550)
  expect(menu()).toHaveLength(8)
  await name.trigger('pointerup', touch)
  await name.trigger('contextmenu', { clientX: 32, clientY: 20 })
  expect(menu()[0].textContent).toBe(t('common.refresh'))
  menu()[0].click()
  await flushPromises()
  expect(menu()).toHaveLength(0)
  expect(reads('/dict-types/1/items')).toBe(2)
  expect(reads('/dict-types/2/items')).toBe(1)
  expect(router.currentRoute.value.path).toBe(path(2))
})

it('常规入口自动选择第一条，跨页点选只更新右栏，各类型保留独立筛选', async () => {
  await workspace.navigate('/dicts')
  await flushPromises()
  const tab = workspace.current.value
  expect(selected()).toBe('1')
  await detail().setValue('明细甲')
  await page('next')
  expect([ids()[0], selected()]).toEqual(['11', '11'])
  await detail().setValue('明细乙')
  await page('next')
  await choose(22)
  expect([ids().length, selected()]).toEqual([5, '22'])
  expect(router.currentRoute.value.query.dictTypeId).toBe('22')
  expect(tab?.route.fullPath).toBe('/dicts?dictTypeId=22')
  await page('prev')
  expect(detail().element.value).toBe('明细乙')
  await page('prev')
  expect(detail().element.value).toBe('明细甲')
  expect(workspace.current.value).toBe(tab)
  expect(router.currentRoute.value.path).toBe('/dicts')
  expect(workspace.tabs).toHaveLength(2)
})

it('搜索防抖期间禁用旧结果，无匹配时清空明细，清空条件恢复首项', async () => {
  await directory().setValue('类型2')
  expect(host.get<HTMLButtonElement>('[data-id="1"]').element.disabled).toBe(true)
  expect(host.get('.directory .t-pagination__btn-next').classes().includes('t-is-disabled')).toBe(true)
  await vi.advanceTimersByTimeAsync(230)
  await flushPromises()
  expect([ids()[0], selected()]).toEqual(['20', '20'])
  await search('无此类型')
  expect(ids()).toHaveLength(0)
  expect(host.find('.items .t-table').exists()).toBe(false)
  await search('')
  expect(selected()).toBe('1')
})

it('切换类型时迟到的明细不能覆盖新类型或被导出', async () => {
  let resolve!: (value: unknown) => void
  send.mockImplementationOnce(() => new Promise(done => { resolve = done }))
  await choose(2)
  await choose(3)
  resolve({ total: 1, items: [{ id: '2', label: '旧结果', status: 'ENABLED' }] })
  await flushPromises()
  expect(selected()).toBe('3')
  expect(host.get('.items').text()).toContain('内容3')
  expect(host.get('.items').text()).not.toContain('旧结果')
  expect(host.getComponent({ name: 'TableRightToolbar' }).props('tools').path).toBe('/dict-items')
  expect(workspace.tabs).toHaveLength(1)
  expect(reads('/dict-types/3/items')).toBe(1)
})

it('跨页深链定位目标，独立页签来回保留目录、明细筛选及未保存的弹窗', async () => {
  await workspace.navigate(path(22))
  await flushPromises()
  expect(selected()).toBe('22')
  expect(reads('/dict-types/22')).toBe(1)
  await search('类型2')
  await detail().setValue('明细乙')
  await click('.page-heading .t-button--theme-primary')
  const draftName = () => new DOMWrapper(document.body).get<HTMLInputElement>('.t-dialog input[aria-label="显示名称"]')
  await draftName().setValue('尚未保存')
  const tab = workspace.current.value!
  expect(tabDirty(tab)).toBe(true)
  const confirm = vi.spyOn(dialogs,'confirmAction').mockRejectedValueOnce('cancel').mockResolvedValueOnce(undefined)
  await switchTab(1)
  expect(workspace.current.value).toBe(tab)
  expect(confirm.mock.calls[0][0]).toBe(t('workspace.keepDraft'))
  await switchTab(1)
  expect(selected()).toBe('1')
  await switchTab(22)
  expect(workspace.current.value).toBe(tab)
  expect([directory().element.value, selected(), detail().element.value]).toEqual(['类型2', '22', '明细乙'])
  expect(draftName().element.value).toBe('尚未保存')
  expect(tabDirty(tab)).toBe(true)
})

it('按查询参数固定跨页类型，点选后刷新仍定位新类型',async () => {
  await router.push('/dicts?dictTypeId=22')
  await flushPromises()
  expect(selected()).toBe('22')
  await choose(5)
  expect(router.currentRoute.value.fullPath).toBe('/dicts?dictTypeId=5')
  await workspace.act('refresh', workspace.current.value!)
  await flushPromises()
  expect(selected()).toBe('5')
})
it('字典类型开关独立于整行选择按钮，更新后保留当前选中项',async () => {
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  const session = useSessionStore()
  const reload = vi.spyOn(session,'reloadDictionaries').mockResolvedValue(undefined)
  session.current = { ...session.current!,tenantId:'0',isSuperAdmin:true,tenant:{...session.tenant!,id:'0'} }
  await flushPromises()
  const target = host.findAll('.type-row')[1]
  expect(target.find('.choose .row-status-switch').exists()).toBe(false)
  send.mockResolvedValueOnce({...types[1],version:8}).mockResolvedValueOnce({})
  await target.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(send).toHaveBeenCalledWith('/dict-types/2',{method:'PUT',body:expect.objectContaining({status:2,version:8})})
  expect(reload).toHaveBeenCalledOnce()
  expect(selected()).toBe('1')
})
it('设为默认时再次校验字典项状态、归属和类型，拒绝写入已变更或不可编辑的记录', async () => {
  const item = { id:'42', version:3, ownerScope:'TENANT', status:1, dictTypeId:'1', isDefault:false }
  for (const change of [{status:2},{isDefault:true},{ownerScope:'SYSTEM'},{dictTypeId:'2'},{isEnum:true}]) {
    send.mockResolvedValueOnce({ ...item, ...change })
    await expect(setDictionaryDefault(useSessionStore(), item, types[0])).rejects.toThrow()
  }
  expect(send.mock.calls.every(([, options]) => !options?.method)).toBe(true)
})
it('字典启停取原始详情并保留列表版本，拒绝枚举和跨类型更新',async () => {
  const session = useSessionStore()
  const item = { id:'42', version:3, ownerScope:'TENANT', label:'Raw', status:1, value:'ok',dictTypeId:'1' }
  send.mockResolvedValueOnce(item).mockResolvedValueOnce({})
  await toggleDictionary(session,{ ...item,label:'Translated',version:2 },types[0])
  expect(send).toHaveBeenLastCalledWith('/dict-items/42', { method:'PUT', body:expect.objectContaining({
    status:2,label:'Raw',ownerScope:'TENANT',dictTypeId:'1',version:2,
  }) })
  send.mockResolvedValueOnce(item)
  await expect(toggleDictionary(session,item,types[1])).rejects.toThrow()
  send.mockResolvedValueOnce({ ...item,isEnum:true })
  await expect(toggleDictionary(session,item,types[0])).rejects.toThrow()
  session.current!.isSuperAdmin = true
  session.current = { ...session.current!,tenantId:'0',isSuperAdmin:true,tenant:{...session.tenant!,id:'0'} }
  session.current!.permissions.push('dict.manage')
  send.mockResolvedValueOnce({ ...types[0],sysFlag:'N',status:2,version:4 }).mockResolvedValueOnce({})
  await toggleDictionary(session,{ ...types[0],status:2 })
  expect(send).toHaveBeenLastCalledWith('/dict-types/1',{ method:'PUT',body:expect.objectContaining({status:1,version:4}) })
  send.mockResolvedValueOnce({ ...types[0],sysFlag:'Y' })
  await expect(toggleDictionary(session,types[0])).rejects.toThrow()
})

it('字典枚举徽标随当前类型切换，兼容两种枚举标记并区分一般内置类型', async () => {
  const items = [{ ...types[0], isEnum:true }, { ...types[1], source:'ENUM' }, { ...types[2], sysFlag:'Y' }]
  send.mockResolvedValueOnce({ items, total:items.length, pageSize:10 })
  await host.get('.facet-search').trigger('submit')
  await flushPromises()
  expect(host.findAll('.choose .t-tag--light-outline[data-tone="info"]').map(badge => badge.text())).toEqual(['枚举','枚举'])
  for (const id of [1,2]) {
    await choose(id)
    expect(host.get('.choose[aria-pressed="true"] .t-tag--light-outline[data-tone="info"] > span').attributes('title')).toBe('枚举（只读）')
    expect(host.get('.choose[aria-pressed="true"] strong.tag-line > .t-tag').text()).toBe('枚举')
    expect(host.get('.items h1.tag-line > .t-tag--light-outline[data-tone="info"]').text()).toBe('枚举（只读）')
    expect(host.get('.items .page-heading').text()).not.toContain(t('dictionary.addItem'))
  }
  await choose(3)
  expect(host.find('.choose[aria-pressed="true"] .t-tag--light-outline[data-tone="info"]').exists()).toBe(false)
  expect(host.find('.items h1 .t-tag--light-outline[data-tone="info"]').exists()).toBe(false)
  expect(host.get('.items .page-heading').text()).toContain(t('dictionary.addItem'))
})

it('滚动箭头按视宽翻动，兼容 RTL、首尾禁用和侧栏尺寸变化', async () => {
  await workspace.navigate(path(2))
  await flushPromises()
  const bar = host.get('.tab-window').element
  const strip = host.get<HTMLElement>('.sheet-strip').element
  const track = host.get('.sheet-track').element
  let width = 300
  Object.defineProperty(bar,'clientWidth',{get:()=>width})
  Object.defineProperty(track,'offsetWidth',{value:501})
  Object.defineProperty(strip,'clientWidth',{value:240})
  Object.defineProperty(strip,'scrollWidth',{value:501})
  const scroll = vi.fn()
  strip.scrollBy = scroll
  try {
    window.dispatchEvent(new Event('resize'))
    await flushPromises()
    expect(host.get('.tab-prev').attributes('disabled')).toBeDefined()
    await click('.tab-next')
    expect(scroll).toHaveBeenLastCalledWith({left:168,behavior:'smooth'})
    strip.scrollLeft = 261
    await host.get('.sheet-strip').trigger('scroll')
    expect(host.get('.tab-next').attributes('disabled')).toBeDefined()
    expect(host.get('.sheet-strip').classes()).toContain('fade-start')
    localeState.direction = 'rtl'
    strip.scrollLeft = -261
    await host.get('.sheet-strip').trigger('scroll')
    await click('.tab-prev')
    expect(scroll).toHaveBeenLastCalledWith({left:168,behavior:'smooth'})
    width = 500
    window.dispatchEvent(new Event('resize'))
    await flushPromises()
    expect(host.find('.tab-next').exists()).toBe(false)
  } finally { localeState.direction = 'ltr' }
})

it('全部页签清单可切换、标识未保存、取消批量关闭以及关闭单页和其他页', async () => {
  await workspace.navigate(path(2))
  await workspace.navigate(path(3))
  await flushPromises()
  await click('.tab-more')
  expect(host.findAll('.tab-entry')).toHaveLength(3)
  expect(host.get('.tab-entry.chosen').text()).toContain('· 3')
  await click('.tab-entry:first-child .tab-pick')
  expect(router.currentRoute.value.path).toBe(path(1))
  const confirm = vi.spyOn(dialogs, 'confirmAction').mockRejectedValueOnce('cancel')
    .mockResolvedValue(undefined)
  workspace.tabs[1].state.guards.add({dirty:()=>true,pending:()=>false})
  await click('.tab-more')
  expect(host.find('.tab-entry:nth-child(2) .edit-flag').exists()).toBe(true)
  await click('[data-action=all]')
  expect(confirm).toHaveBeenCalledTimes(1)
  expect(workspace.tabs).toHaveLength(3)
  await click('.tab-more')
  await click('.tab-entry:nth-child(2) .tab-control')
  expect(confirm).toHaveBeenCalledTimes(2)
  expect(workspace.tabs).toHaveLength(2)
  await click('.tab-more')
  await click('[data-action=others]')
  expect(workspace.tabs).toHaveLength(1)
  expect(host.find('.tab-more').exists()).toBe(false)
})

it('右键按目标页签执行八项动作，空白点击收起，批量关闭与下拉均跳过固定页', async () => {
  const first = workspace.current.value!
  await workspace.navigate(path(2))
  await workspace.navigate(path(3))
  await flushPromises()
  const action = (id:string) => document.querySelector<HTMLButtonElement>('.tab-context-menu [data-action="'+id+'"]')!
  const open = async (i:number) => {
    await host.findAll('.sheet')[i].trigger('contextmenu',{ clientX:12,clientY:16 })
    await flushPromises()
  }
  await open(1)
  expect([...document.querySelectorAll<HTMLElement>('.tab-context-menu [data-action]')].map(b => b.dataset.action))
    .toEqual(['refresh','pin','maximize','single','left','right','others','all'])
  document.body.click()
  await flushPromises()
  expect(action('pin')).toBeNull()
  await open(0)
  action('pin').click()
  await flushPromises()
  expect(isPinned(first)).toBe(true)
  await open(0)
  expect(action('single').disabled).toBe(true)
  expect(action('pin').textContent).toContain(t('workspace.unpin'))
  await open(1)
  expect(action('left').disabled).toBe(true)
  expect(action('right').disabled).toBe(false)
  action('right').click()
  await flushPromises()
  expect(workspace.tabs.map(tab => tab.route.path)).toEqual([path(1),path(2)])
  await open(1)
  expect(action('others').disabled).toBe(true)
  document.body.click()
  await click('.tab-more')
  expect(host.get<HTMLButtonElement>('.tab-batch [data-action=others]').element.disabled).toBe(true)
  await open(1)
  expect(host.find('.tabs-overview').exists()).toBe(false)
  action('all').click()
  await flushPromises()
  expect(workspace.tabs).toEqual([first])
})

it('固定页签不随批量关闭而丢失，可还原最大化并取消固定',async()=>{
  const first = workspace.current.value!
  expect(cachePage(first)).toBe(true)
  expect(cachePage({...first,menu:{ ...first.menu!,keepAlive:false }})).toBe(false)
  expect(isPinned({...first,menu:{ ...first.menu!,affixTab:true }})).toBe(true)
  expect(isPinned({...first,route:{ ...first.route,path:'/home' },pinned:false})).toBe(true)
  await workspace.act('pin',first)
  expect(host.find('.sheet-x').exists()).toBe(false)
  await workspace.act('maximize',first)
  expect(workspace.maximized.value).toBe(true)
  await workspace.act('maximize',first)
  expect(workspace.maximized.value).toBe(false)
  await workspace.navigate(path(2))
  await flushPromises()
  await workspace.act('all',workspace.current.value)
  expect(workspace.tabs).toHaveLength(1)
  expect(workspace.current.value).toBe(first)
  await workspace.act('pin',first)
  expect(host.find('.sheet-x').exists()).toBe(true)
})

it('目录只识别正式查询参数，右侧空白可选中而行内操作不会切换字典', async () => {
  await router.push('/dicts?typeId=3')
  await flushPromises()
  expect(selected()).toBe('1')
  const row = host.findAll('.type-row')[1]
  const button = row.get<HTMLButtonElement>('button.choose')
  await button.trigger('mousedown')
  button.element.style.position = 'relative'
  await row.trigger('mouseup')
  await row.trigger('click')
  await flushPromises()
  expect(selected()).toBe('2')
  expect(router.currentRoute.value.query.dictTypeId).toBe('2')
  const third = host.findAll('.type-row')[2]
  await third.get('.type-actions').trigger('click')
  await third.get('.type-status').trigger('click')
  expect(selected()).toBe('2')
  const chooseButton = third.get<HTMLButtonElement>('button.choose')
  chooseButton.element.focus()
  expect(document.activeElement).toBe(chooseButton.element)
  chooseButton.element.click()
  await flushPromises()
  expect(selected()).toBe('3')
})
