import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { ElSelect, ElOption } from 'element-plus'
import { adminRoutes } from '../src/router/adminRouteRegistry'
import { Document, Picture } from '@element-plus/icons-vue'
import { effectScope, h, nextTick, ref } from 'vue'
import BrandLogo from '../src/components/BrandLogo.vue'
import AppearanceControls from '../src/components/AppearanceControls.vue'
import { changeAppearance, crestColors, useBrandFavicon } from '../src/appearance/useAppearance'
import { createPinia, setActivePinia } from 'pinia'
import { loadApiConfiguration } from '../src/utils/apiClient'
import ListPagination from '../src/components/ListPagination.vue'
import IconLibraryPage from '../src/modules/devtools/pages/IconLibraryPage.vue'
import { iconNames, menuIcon } from '../src/modules/menu/iconRegistry'
import MenuIconPicker from '../src/modules/menu/MenuIconPicker.vue'
import { providerIcons } from '../src/modules/identity/components/AuthProviderIcon.vue'
import { packs, packFor } from '../src/modules/menu/offlineIcons'
import { customIcons, scanCustomIcons } from '../src/modules/menu/customIcons'
import { elementNames } from '../src/modules/menu/elementIcons'
import OfflineIcon from '../src/modules/menu/OfflineIcon.vue'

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
    titleKey:'devtools.icons.title', menuCode:'icon-library', permission:'ops.view', navigationIcon:Picture, scope:'COMMON',
  })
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

it('registers the offline sets only on demand, sharing the same pending load',async()=>{
  expect(packs.ri.names.value).toBeUndefined()
  expect(packs['simple-icons'].names.value).toBeUndefined()
  const first=packs.ri.ensure()
  expect(packs.ri.ensure()).toBe(first)
  await first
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
  const writeText=vi.fn()
  vi.stubGlobal('navigator',{...navigator,clipboard:{writeText}})
  setActivePinia(createPinia())
  vi.mocked(fetch).mockResolvedValueOnce(new Response('API_BASE_URL=/api\nPAGE_DEFAULT_SIZE=20\nPAGE_MAX_SIZE=100\nPAGE_SIZE_OPTIONS=20,50,100\nTENANT_SEARCH_SIZE=10\nWORKBENCH_RECENT_SIZE=5'))
    .mockResolvedValueOnce(new Response(''))
  await loadApiConfiguration()
  vi.mocked(fetch).mockClear()
  const view=mount(IconLibraryPage,{ attachTo:document.body })
  return { view, writeText }
}

const menuItems = () => Array.from(document.querySelectorAll<HTMLButtonElement>('.icon-copy-menu [role=menuitem]'))

it('copies on click and offers per-card actions that dismiss on escape or an outside press', async()=>{
  const {view,writeText} = await openLibrary()
  expect(view.get('.toolbar .copy-hint').text()).toBe('左键点击复制图标名，右键可选择复制组件代码')
  expect(view.find('.toolbar button[aria-pressed]').exists()).toBe(false)
  const [first,second] = view.findAll('.icon-grid button')
  await first.trigger('click')
  expect(writeText).toHaveBeenCalledWith(elementNames[0])
  await second.trigger('contextmenu',{clientX:20,clientY:40})
  expect(writeText).toHaveBeenCalledTimes(1)
  expect(menuItems().map(item=>item.textContent)).toEqual(['复制图标名','复制组件代码'])
  expect(document.activeElement).toBe(menuItems()[0])
  menuItems()[0].click()
  await nextTick()
  expect(writeText).toHaveBeenLastCalledWith(elementNames[1])
  expect(menuItems()).toHaveLength(0)
  await second.trigger('keydown',{key:'F10',shiftKey:true})
  expect(menuItems()).toHaveLength(2)
  document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))
  await nextTick()
  expect(menuItems()).toHaveLength(0)
  expect(document.activeElement).toBe(second.element)
  await first.trigger('contextmenu')
  document.body.dispatchEvent(new Event('pointerdown',{bubbles:true}))
  await nextTick()
  expect(menuItems()).toHaveLength(0)
  expect(writeText).toHaveBeenCalledTimes(2)
})

it('allows long press without copying on release or opening during a swipe', async()=>{
  const {view,writeText} = await openLibrary()
  const card = view.get('.icon-grid button')
  const touches = [{clientX:30,clientY:50}]
  vi.useFakeTimers()
  try {
    await card.trigger('touchstart',{touches})
    await card.trigger('touchmove')
    await vi.advanceTimersByTimeAsync(550)
    expect(menuItems()).toHaveLength(0)
    await card.trigger('touchstart',{touches})
    await vi.advanceTimersByTimeAsync(550)
    await card.trigger('touchend')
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
  expect(tabs.map(tab=>tab.text().replace(/\s*\(\d+\)$/, ''))).toEqual([
    '全部','Element Plus','Remix Icon','TDesign','IconPark','Ant Design','Simple Icons','自定义 SVG',
  ])
  const cards=()=>view.findAll('.icon-grid button')
  const input=view.get('.library input')
  expect(iconNames.length).toBe(98)
  expect(elementNames.length).toBeGreaterThanOrEqual(293)
  const pagination = view.getComponent(ListPagination)
  expect(pagination.props()).toMatchObject({ page:1, size:20, total:elementNames.length, jumper:true })
  expect(view.find('.el-pagination__jump').exists()).toBe(true)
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
  expect(writeText).toHaveBeenLastCalledWith('<el-icon><AlarmClock /></el-icon>')
  await cards()[0].trigger('click')
  expect(writeText).toHaveBeenLastCalledWith('AlarmClock')
  await input.setValue('custom:luxiu-logo')
  await copyCode()
  expect(writeText).toHaveBeenLastCalledWith('<el-icon><OfflineIcon name="custom:luxiu-logo" /></el-icon>')
  expect(cards().map(card=>card.text())).toEqual(['custom:luxiu-logo'])
  await tabs[3].trigger('click')
  await input.setValue('')
  expect(tabs[0].attributes('aria-selected')).toBe('true')
  const full = new Set([...elementNames,...Object.values(packs).flatMap(pack=>pack.names.value!),...customIcons.keys()])
  expect(pagination.props('total')).toBe(full.size)
  const samples = ['ri:shield-check-line',...newIcons.map(([,name])=>name),'simple-icons:wechat']
  for (const [index,name] of samples.entries()) {
    await input.setValue('')
    await tabs[index+2].trigger('click')
    await flushPromises()
    const first=cards()[0].text()
    await view.get('.btn-next').trigger('click')
    await nextTick()
    expect(cards()[0].text()).not.toBe(first)
    await input.setValue(name)
    expect(cards()[0].text()).toBe(name)
    await cards()[0].trigger('click')
    expect(writeText).toHaveBeenLastCalledWith(name)
    await copyCode()
    expect(writeText).toHaveBeenLastCalledWith('<el-icon><OfflineIcon name="'+name+'" /></el-icon>')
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
  picker.getComponent(ElSelect).props('filterMethod')!('home')
  await nextTick()
  const names = picker.findAllComponents(ElOption).map(option=>String(option.props('value')))
  for (const prefix of Object.keys(packs)) expect(names.slice(0,6).some(name=>name.startsWith(prefix+':'))).toBe(true)
  for (const name of ['ri:shield-check-line','simple-icons:wechat','DArrowLeft',...newIcons.map(([,name])=>name)]) {
    picker.getComponent(ElSelect).props('filterMethod')!(name)
    await nextTick()
    expect(picker.findAllComponents(ElOption).map(option=>option.props('value'))).toContain(name)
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
    expect(picker.findAllComponents(ElOption).some(o=>o.props('value')===name)).toBe(true)
  } finally { customIcons.delete(name) }
})
