import * as icons from 'tdesign-icons-vue-next'
import { ImageIcon, FileIcon as Document } from 'tdesign-icons-vue-next'
import { mockClipboardCopy, selectOptions } from './controlQueries'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { adminRoutes } from '../src/router/adminRouteRegistry'
import { effectScope, h, nextTick, ref } from 'vue'
import BrandLogo from '../src/components/BrandLogo.vue'
import AppearanceControls from '../src/components/AppearanceControls.vue'
import { changeAppearance, crestColors, useBrandFavicon } from '../src/appearance/useAppearance'
import { createPinia, setActivePinia } from 'pinia'
import { loadApiConfiguration } from '../src/utils/apiClient'
import ListPagination from '../src/components/ListPagination.vue'
import IconLibraryPage from '../src/modules/devtools/pages/IconLibraryPage.vue'
import { iconNames, menuIcon } from '../src/components/icons/iconRegistry'
import MenuIconPicker from '../src/components/icons/MenuIconPicker.vue'
import { providerIcons } from '../src/modules/tenancy/components/AuthProviderIcon.vue'
import { packs, packFor, shellIcon } from '../src/components/icons/offlineIcons'
import { customIcons, scanCustomIcons } from '../src/components/icons/customIcons'
import OfflineIcon from '../src/components/icons/OfflineIcon.vue'

const newIcons = [
  ['tdesign', 'tdesign:home', 24],
  ['icon-park-outline', 'icon-park-outline:home', 48],
  ['ant-design', 'ant-design:home-outlined', 1024],
] as const

enableAutoUnmount(afterEach)
beforeEach(()=>{ vi.stubGlobal('fetch',vi.fn()) })
afterEach(()=>{
  expect(fetch).not.toHaveBeenCalled()
  vi.unstubAllGlobals()
})

it('matches the common developer menu contract',()=>{
  expect(adminRoutes.find(route=>route.path==='devtools/icons')?.meta).toMatchObject({
    titleKey:'devtools.icons.title', menuCode:'icon-library', permission:'ops.view', navigationIcon:ImageIcon,
  })
})

it('renders built-in menu names synchronously with the intended offline TDesign glyphs', () => {
  const builtIns = {
    Translate: icons.TranslateIcon, FileSafety: icons.FileSafetyIcon, SystemLog: icons.SystemLogIcon,
    Stamp: icons.SealIcon, Brush: icons.BrushIcon, PriceTag: icons.TagIcon, House: icons.HomeIcon,
    OfficeBuilding: icons.BuildingIcon, Menu: icons.MenuIcon, TreeSquareDot: icons.TreeSquareDotIcon,
    Briefcase: icons.WorkIcon, Suitcase: icons.WorkIcon, UserSafety: icons.UserSafetyIcon, Usergroup: icons.UsergroupIcon,
    Notebook: icons.BookIcon, User: icons.UserIcon, EditPen: icons.Edit1Icon, Tickets: icons.TicketIcon,
    Share: icons.ShareIcon, Promotion: icons.SendIcon, Collection: icons.BookIcon, Key: icons.KeyIcon,
    Location: icons.LocationIcon, Files: icons.FileCopyIcon, Bell: icons.NotificationIcon, Setting: icons.SettingIcon,
    Folder: icons.FolderIcon, DataBoard: icons.DashboardIcon, Monitor: icons.DesktopIcon, Timer: icons.TimeIcon,
    Tools: icons.ToolsIcon, Picture: icons.ImageIcon, DataAnalysis: icons.ChartAnalyticsIcon, Printer: icons.PrintIcon,
    Connection: icons.TreeRoundDotIcon, Box: icons.LayersIcon, Reading: icons.BookOpenIcon, ChatDotRound: icons.ChatBubbleIcon,
  }
  for (const [name, icon] of Object.entries(builtIns)) expect(menuIcon(name), name).toBe(icon)
  expect(iconNames.filter(name => menuIcon(name) === Document)).toEqual(['Document'])
  const view = mount({ render: () => h('nav', Object.keys(builtIns).map(name => h(menuIcon(name)))) })
  expect(view.findAll('svg')).toHaveLength(Object.keys(builtIns).length)
  expect(view.findComponent(OfflineIcon).exists()).toBe(false)
})

it('renders the shell and all five providers without requesting either offline collection', () => {
  const controls = mount(AppearanceControls)
  expect(controls.get('.theme-trigger svg path').attributes('d')).toBeTruthy()
  for (const name of ['Globe','WECOM','FEISHU','OIDC','DINGTALK','LDAP']) {
    const item = mount({ render: () => h(menuIcon(name)) })
    expect(item.get('svg path').attributes('d')).toBeTruthy()
    if (name !== 'Globe') expect(item.get('svg').attributes('data-provider')).toBe(name)
  }
  expect(providerIcons.WECOM).toBe('tdesign:logo-wecom')
  expect(providerIcons.FEISHU).toBe('icon-park-outline:new-lark')
  expect(customIcons.has('custom:wecom')).toBe(false)
  expect(customIcons.has('custom:feishu')).toBe(false)
  for (const pack of Object.values(packs)) expect(pack.names.value).toBeUndefined()
})

it('keeps a full brand title, falls back on a failed image and retries when tenants change', async () => {
  const title = 'Company'.repeat(16)
  const logo = mount(BrandLogo, { props: { title, logoUrl: '/bad.png' } })
  expect(logo.attributes('title')).toBe(title)
  expect(logo.get('.brand-name').text()).toBe(title)
  await logo.get('img').trigger('error')
  expect(logo.find('img').exists()).toBe(false)
  expect(logo.findAll('.brand-mark path')).toHaveLength(3)
  await logo.setProps({ compact: true, logoUrl: '/new.png' })
  expect(logo.get('img').attributes('src')).toBe('/new.png')
  expect(logo.find('.brand-name').exists()).toBe(false)
  expect(logo.attributes('aria-label')).toBe(title)
  await logo.setProps({ compact: false, title: ' ', logoUrl: '' })
  expect(logo.text()).toBe('LuXiu')
  expect(logo.findAll('.brand-mark path')).toHaveLength(3)
})
it('updates the favicon only for the active tenant and restores the theme icon on clear', async () => {
  const images: HTMLImageElement[] = []
  const scope = effectScope()
  const url = ref('/first.png')
  const favicon = () => document.querySelector<HTMLLinkElement>('link[rel=icon]')?.href
  vi.stubGlobal('Image', class {
    constructor() {
      const image = document.createElement('img')
      images.push(image)
      return image
    }
  })
  try {
    scope.run(() => useBrandFavicon(() => url.value))
    url.value = '/second.png'
    await nextTick()
    images[1].dispatchEvent(new Event('load'))
    images[0].dispatchEvent(new Event('load'))
    expect(favicon()).toMatch(/\/second\.png$/)
    url.value = ''
    await nextTick()
    expect(favicon()).toMatch(/^data:image\//)
  } finally {
    scope.stop()
  }
})
it('shares the three logo paths and theme colours with the favicon', () => {
  const logo = mount(BrandLogo)
  const paths = logo.findAll('.brand-mark path').map(path => path.attributes('d'))
  expect(paths).toHaveLength(3)
  const custom = mount(OfflineIcon,{ props:{name:'custom:luxiu-logo'} })
  expect(custom.findAll('path').map(path => path.attributes('d'))).toEqual(paths)
  for (const mode of ['dark', 'light'] as const) {
    changeAppearance({theme:'red', mode})
    const svg = decodeURIComponent(document.querySelector<HTMLLinkElement>('link[rel=icon]')!.href)
    paths.forEach((path, i) => {
      expect(svg).toContain(path)
      expect(svg).toContain(crestColors.value[i])
      expect(document.documentElement.style.getPropertyValue('--lx-crest-' + i)).toBe(crestColors.value[i])
    })
  }
})

it('inlines every menu badge and rich text tool and reuses resolved icon components', () => {
  const glyphs = [
    'folder-3-line', 'window-line', 'bar-chart-box-line', 'external-link-line', 'equalizer-line',
    'bold', 'italic', 'underline', 'strikethrough', 'h-2', 'h-3', 'list-unordered', 'list-ordered',
    'double-quotes-l', 'code-block', 'link', 'align-left', 'align-center', 'align-right',
    'arrow-go-back-line', 'arrow-go-forward-line', 'format-clear',
  ]
  for (const name of glyphs) {
    const key = 'ri:' + name
    expect(shellIcon(key)?.body, key).toBeTruthy()
    const icon = mount(OfflineIcon, { props:{ name:key } })
    expect(icon.find('svg').exists(), key).toBe(true)
    expect(icon.findComponent(Document).exists(), key).toBe(false)
  }
  for (const name of ['WECOM', 'ri:shield-check-line', 'tdesign:home']) expect(menuIcon(name)).toBe(menuIcon(name))
  expect(menuIcon()).toBe(icons.AppIcon)
  expect(packs.ri.names.value).toBeUndefined()
})

it('registers the offline sets only on demand, sharing the same pending load',async()=>{
  expect(packs.ri.names.value).toBeUndefined()
  expect(packs['simple-icons'].names.value).toBeUndefined()
  const loading = mount(OfflineIcon,{props:{name:'ri:shield-check-line'}})
  expect(loading.findComponent(Document).exists()).toBe(false)
  expect(loading.get('span').classes()).toEqual(expect.arrayContaining(['size-[1em]', 'opacity-0']))
  const first=packs.ri.ensure()
  expect(packs.ri.ensure()).toBe(first)
  await first
  await nextTick()
  expect(loading.get('svg path').attributes('d')).toBeTruthy()
  expect(packs.ri.names.value?.length).toBeGreaterThan(3000)
  expect(packs['simple-icons'].names.value).toBeUndefined()
  const icon=mount(OfflineIcon,{props:{name:'ri:shield-check-line'}})
  expect(icon.get('svg path').attributes('d')).toBeTruthy()
  await icon.setProps({name:'simple-icons:wechat'})
  await packs['simple-icons'].ensure()
  await nextTick()
  expect(packs['simple-icons'].names.value?.length).toBeGreaterThan(3000)
  expect(icon.get('svg path').attributes('d')).toBeTruthy()
})

it('loads only the matching local pack for each new menu prefix and renders its native viewBox',async()=>{
  expect(packFor('constructor:home')).toBeUndefined()
  expect(packFor('tdesign:../home')).toBeUndefined()
  for (const [prefix, name, size] of newIcons) {
    const pack = packs[prefix]
    expect(packFor(prefix + ':')).toBe(pack)
    expect(packFor(name)).toBe(pack)
    expect(pack.names.value).toBeUndefined()
    const view = mount({render:()=>h(menuIcon(name))})
    await vi.waitFor(()=>expect(pack.names.value).toContain(name))
    expect(view.get('svg').attributes('viewBox')).toBe('0 0 '+size+' '+size)
    expect(view.get('svg path').attributes('d')).toBeTruthy()
  }
})

async function openLibrary() {
  const writeText=mockClipboardCopy()
  const pinia = createPinia()
  setActivePinia(pinia)
  vi.mocked(fetch).mockResolvedValueOnce(new Response('API_BASE_URL=/api\nPAGE_DEFAULT_SIZE=20\nPAGE_MAX_SIZE=100\nPAGE_SIZE_OPTIONS=20,50,100\nTENANT_SEARCH_SIZE=10\nWORKBENCH_RECENT_SIZE=5'))
    .mockResolvedValueOnce(new Response(''))
  await loadApiConfiguration()
  vi.mocked(fetch).mockClear()
  const view=mount(IconLibraryPage,{ attachTo:document.body, global:{ plugins:[pinia] } })
  return { view, writeText }
}

const menuItems = () => Array.from(document.querySelectorAll<HTMLButtonElement>('.icon-copy-menu [role=menuitem]'))

it('copies on click and offers per-card actions that dismiss on escape or an outside press', async()=>{
  const {view,writeText} = await openLibrary()
  expect(view.get('.toolbar .copy-hint').text()).toBe('左键点击复制图标名，右键可选择复制组件代码')
  expect(view.find('.toolbar button[aria-pressed]').exists()).toBe(false)
  const [first,second] = view.findAll('.icon-grid button')
  await first.trigger('click')
  expect(writeText).toHaveBeenCalledWith(iconNames[0])
  await second.trigger('contextmenu',{clientX:20,clientY:40})
  await flushPromises()
  expect(writeText).toHaveBeenCalledTimes(1)
  expect(menuItems().map(item=>item.textContent)).toEqual(['复制图标名','复制组件代码'])
  expect(document.activeElement).toBe(menuItems()[0])
  menuItems()[0].click()
  await nextTick()
  expect(writeText).toHaveBeenLastCalledWith(iconNames[1])
  expect(menuItems()).toHaveLength(0)
  await second.trigger('keydown',{key:'F10',shiftKey:true})
  expect(menuItems()).toHaveLength(2)
  document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))
  await nextTick()
  expect(menuItems()).toHaveLength(0)
  expect(document.activeElement).toBe(second.element)
  await first.trigger('contextmenu')
  await new Promise(resolve => setTimeout(resolve, 0))
  document.body.click()
  await nextTick()
  expect(menuItems()).toHaveLength(0)
  expect(writeText).toHaveBeenCalledTimes(2)
})

it('allows long press without copying on release or opening during a swipe', async()=>{
  const {view,writeText} = await openLibrary()
  const card = view.get('.icon-grid button')
  const touch = { pointerType: 'touch', clientX: 30, clientY: 50 }
  vi.useFakeTimers()
  try {
    await card.trigger('pointerdown', touch)
    await card.trigger('pointermove', { ...touch, clientX: 60 })
    await vi.advanceTimersByTimeAsync(550)
    expect(menuItems()).toHaveLength(0)
    await card.trigger('pointerdown', touch)
    await vi.advanceTimersByTimeAsync(550)
    await card.trigger('pointerup', touch)
    await card.trigger('click')
    expect(menuItems()).toHaveLength(2)
    expect(writeText).not.toHaveBeenCalled()
  } finally { vi.useRealTimers() }
})

it('filters, pages and copies names and component snippets across the eight groups',async()=>{
  const {view,writeText}=await openLibrary()
  async function copyCode() {
    await cards()[0].trigger('contextmenu',{clientX:25,clientY:50})
    menuItems()[1].click()
    await nextTick()
    expect(menuItems()).toHaveLength(0)
  }
  const tabs=view.findAll('[role=tab]')
  expect(tabs).toHaveLength(8)
  expect(tabs.every(tab => tab.classes().includes('t-button') && tab.find('svg').exists())).toBe(true)
  expect(tabs.map(tab=>tab.text().replace(/\s*\(\d+\)$/, ''))).toEqual([
    '全部','菜单图标','Remix Icon','TDesign','IconPark','Ant Design','Simple Icons','自定义 SVG',
  ])
  const cards=()=>view.findAll('.icon-grid button')
  const input=view.get('.library input')
  expect(iconNames.length).toBe(107)
  expect(new Set(iconNames).size).toBe(iconNames.length)
  const pagination = view.getComponent(ListPagination)
  expect(pagination.props()).toMatchObject({ page:1, size:20, total:iconNames.length, jumper:true })
  expect(view.find('.t-pagination__jump').exists()).toBe(true)
  expect(cards()).toHaveLength(20)
  const grid = view.get('.icon-scroll').element
  grid.scrollTop = 120
  pagination.vm.$emit('change', 2)
  await nextTick()
  expect(grid.scrollTop).toBe(0)
  pagination.vm.$emit('size', 50)
  await nextTick()
  expect(pagination.props('page')).toBe(1)
  expect(cards()).toHaveLength(50)
  expect(tabs[1].attributes('aria-selected')).toBe('true')
  const requests = Object.values(packs).map(pack=>vi.spyOn(pack,'ensure'))
  await input.setValue('  HOME  ')
  await flushPromises()
  for (const request of requests) expect(request).toHaveBeenCalled()
  expect(tabs[0].attributes('aria-selected')).toBe('true')
  await vi.waitFor(()=>expect(cards().length).toBeGreaterThan(0))
  const home = cards().map(card=>card.text())
  expect(new Set(home).size).toBe(home.length)
  expect(home).toContain('HomeFilled')
  for (const prefix of Object.keys(packs)) expect(home.some(name=>name.startsWith(prefix+':'))).toBe(true)
  const total = pagination.props('total')
  await tabs[3].trigger('click')
  expect(cards().map(card=>card.text())).toEqual(['tdesign:home','tdesign:home-filled'])
  await tabs[0].trigger('click')
  expect(pagination.props('total')).toBe(total)
  await input.setValue('AlarmClock')
  expect(cards().map(card=>card.text())).toEqual(['AlarmClock'])
  await copyCode()
  expect(writeText).toHaveBeenLastCalledWith("<component :is=\"menuIcon('AlarmClock')\" />")
  await cards()[0].trigger('click')
  expect(writeText).toHaveBeenLastCalledWith('AlarmClock')
  await input.setValue('custom:luxiu-logo')
  await copyCode()
  expect(writeText).toHaveBeenLastCalledWith('<OfflineIcon name="custom:luxiu-logo" />')
  expect(cards().map(card=>card.text())).toEqual(['custom:luxiu-logo'])
  await tabs[3].trigger('click')
  await input.setValue('')
  expect(tabs[0].attributes('aria-selected')).toBe('true')
  const full = new Set([...iconNames,...Object.values(packs).flatMap(pack=>pack.names.value!),...customIcons.keys()])
  expect(pagination.props('total')).toBe(full.size)
  for (const tab of tabs) {
    await tab.trigger('click')
    await flushPromises()
    expect(tab.attributes('aria-selected')).toBe('true')
    expect(view.findAll('[role=tab][aria-selected=true]')).toHaveLength(1)
    expect(view.find('.library [role=alert]').exists()).toBe(false)
    expect(cards().length).toBeGreaterThan(0)
    expect(cards().every(card => card.find('svg').exists() && !!card.text())).toBe(true)
  }
  const samples = ['ri:shield-check-line',...newIcons.map(([,name])=>name),'simple-icons:wechat']
  for (const [index,name] of samples.entries()) {
    await input.setValue('')
    await tabs[index+2].trigger('click')
    await flushPromises()
    const first=cards()[0].text()
    await view.get('.t-pagination__btn-next').trigger('click')
    await nextTick()
    expect(cards()[0].text()).not.toBe(first)
    await input.setValue(name)
    expect(cards()[0].text()).toBe(name)
    await cards()[0].trigger('click')
    expect(writeText).toHaveBeenLastCalledWith(name)
    await copyCode()
    expect(writeText).toHaveBeenLastCalledWith('<OfflineIcon name="'+name+'" />')
  }
  await input.setValue('')
  await tabs[7].trigger('click')
  expect(cards().map(card=>card.text())).toContain('custom:luxiu-logo')
  await input.setValue('not-an-icon')
  expect(pagination.props('total')).toBe(0)
  expect(view.find('.icon-scroll .table-empty').exists()).toBe(true)
})

it('resolves menu options locally including pasted names and rejects unknown prefixes',async()=>{
  expect(menuIcon('http://bad')).toBe(Document)
  expect(menuIcon('unsupported:logo')).toBe(Document)
  const picker=mount(MenuIconPicker)
  await Promise.all(Object.values(packs).map(pack=>pack.ensure()))
  picker.getComponent(AdaptiveSelect).props('filterMethod')!('home')
  await nextTick()
  const names = selectOptions(picker).map(option=>String(option.value))
  for (const prefix of Object.keys(packs)) expect(names.slice(0,6).some(name=>name.startsWith(prefix+':'))).toBe(true)
  for (const name of ['ri:shield-check-line','simple-icons:wechat','tdesign:chevron-left-double',...newIcons.map(([,name])=>name)]) {
    picker.getComponent(AdaptiveSelect).props('filterMethod')!(name)
    await nextTick()
    expect(selectOptions(picker).map(option => option.value)).toContain(name)
    const icon=mount({render:()=>h(menuIcon(name))})
    await vi.waitFor(()=>expect(icon.find('svg').exists()).toBe(true))
  }
})

it('registers local SVG basenames and accepts only vector geometry',()=>{
  const svg=(body:string)=>'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24">'+body+'</svg>'
  const entries=scanCustomIcons({
    '/custom/logo.svg':svg('<g fill="currentColor"><path d="M1 2L3 4Z"/></g>'),
    '/custom/script.svg':svg('<script/>'), '/custom/invalid.svg':'<svg>',
    '/custom/event.svg':svg('<rect onclick="go()"/>'),
    '/custom/style.svg':svg('<style/>'), '/custom/link.svg':svg('<use href="#id"/>'),
    '/custom/ref.svg':svg('<path fill="url(https://example.org)"/>'),
    '/custom/img.svg':svg('<image/>'), '/custom/html.svg':svg('<foreignObject/>'),
  })
  expect([...entries.keys()]).toEqual(['custom:logo'])
  const logo=mount({render:()=>h(entries.get('custom:logo')!)})
  expect(logo.get('svg').attributes('viewBox')).toBe('0 0 24 24')
  expect(logo.get('path').attributes('d')).toBe('M1 2L3 4Z')
  const name='custom:unit-test-logo'
  customIcons.set(name,entries.get('custom:logo')!)
  try {
    const icon=mount({ render:()=>h(menuIcon(name)) })
    expect(icon.get('svg path').attributes('d')).toBe('M1 2L3 4Z')
    const picker=mount(MenuIconPicker)
    expect(selectOptions(picker).some(o=>o.value===name)).toBe(true)
  } finally { customIcons.delete(name) }
})
