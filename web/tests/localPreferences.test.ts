import { compileStyle } from 'vue/compiler-sfc'
import dialogCss from 'tdesign-vue-next/es/dialog/style/index.css?raw'
import motionCss from '../src/assets/styles/motion.css?raw'
import workspaceCss from '../src/layout/workspace.css?raw'
import dropdownCss from 'tdesign-vue-next/es/dropdown/style/index.css?raw'
import controlsCss from '../src/assets/styles/controls.css?raw'
import { openPopup } from './controlQueries'
import tokens from '../src/assets/styles/tokens.css?raw'
import { mockTransport } from './mockTransport'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick, ref } from 'vue'
import { PageDialog } from '../src/components/PageOverlays'
import { createPinia, disposePinia, getActivePinia, setActivePinia } from 'pinia'
import { flushPromises, mount } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import { Form as TForm, FormItem as TFormItem, Button as TButton, Input as TInput, ConfigProvider as TConfigProvider, Dropdown as TDropdown, RadioGroup as TRadioGroup, Select as TSelect } from 'tdesign-vue-next'
import App from '../src/App.vue'
import AdminLayout from '../src/layout/AdminLayout.vue'
import AccountLoginPage from '../src/modules/tenancy/pages/AccountLoginPage.vue'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import { LineHeight } from '../src/components/icons/offlineIcons'
import ListPagination from '../src/components/ListPagination.vue'
import AdaptiveTable from '../src/components/AdaptiveTable'
import { appearance, changeAppearance } from '../src/appearance/useAppearance'
import { DEFAULT_LOGIN_APPEARANCE, readLoginAppearance } from '../src/appearance/preferences'
import { motionOptions, useWorkspaceOptions } from '../src/layout/useWorkspaceOptions'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { loadApiConfiguration, setAccessToken } from '../src/utils/apiClient'

const http = vi.fn<(url: string, init: RequestInit) => Promise<Response>>()
const response = (data: unknown) => Response.json({ code:'OK', data })
const key = 'luxiu:workspace:["7","8"]'
const defaults = {
  layoutMode:'split', tabStyle:'CARD', contentWidth:'FLUID', tableDensity:'DEFAULT',
  darkSidebar:false, sidebarCollapsed:false, tableStripe:false,
  motionEnabled:true, pageTransition:'fade-slide', dialogTransition:'scale', themeTransition:'circle',
}
const saved = {
  layoutMode:'classic', tabStyle:'CHROME', contentWidth:'FIXED', tableDensity:'RELAXED',
  darkSidebar:true, sidebarCollapsed:true, tableStripe:true,
  motionEnabled:true, pageTransition:'fade-slide', dialogTransition:'scale', themeTransition:'circle',
} as const
const readLayout = () => JSON.parse(localStorage.getItem(key)!)

beforeEach(async () => {
  localStorage.clear()
  setActivePinia(createPinia())
  useSessionStore().current = { userId:'7',tenant:{id:'8'} } as Identity
  vi.stubGlobal('fetch', mockTransport(http))
  http.mockReset().mockResolvedValueOnce(new Response('API_BASE_URL=/api\nPAGE_DEFAULT_SIZE=20\nPAGE_MAX_SIZE=100\nPAGE_SIZE_OPTIONS=20,50,100\nTENANT_SEARCH_SIZE=10\nWORKBENCH_RECENT_SIZE=5'))
    .mockResolvedValueOnce(new Response(''))
  await loadApiConfiguration()
  http.mockClear()
  setAccessToken('test-session')
  changeAppearance(DEFAULT_LOGIN_APPEARANCE)
})
afterEach(() => {
  disposePinia(getActivePinia()!)
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  setAccessToken('')
  localStorage.clear()
})

async function mountWorkspace(titleKey?: string) {
  const router = createRouter({ history:createMemoryHistory(), routes:[
    { path:'/login', component:AccountLoginPage },
    { path:'/', component:AdminLayout, children:[{ path:'home', meta:{titleKey}, component:{render:() => null} }] },
  ] })
  await router.push('/home')
  const view = mount(App, { attachTo:document.body, global:{ plugins:[getActivePinia()!,router], stubs:{
    WorkspaceSidebar:true, PendingBar:true, InboxLink:true, PageFinder:true,
    TenantSwitcher:true, BrandWatermark:true,
  } } })
  return { view, router }
}

it.each([{ dialogTransition:'none' as const }, { motionEnabled:false }])('closes a real TDesign dialog without waiting for a CSS timer when %o', async options => {
  useWorkspaceOptions().update(options)
  const shown = ref(false)
  const closed = vi.fn()
  const page = defineComponent(() => () => h(PageDialog, { modelValue:shown.value, title:'Preview', onClosed:closed }))
  const view = mount(App, { attachTo:document.body, global:{ plugins:[getActivePinia()!], stubs:{ RouterView:page, transition:false } } })
  try {
    shown.value = true
    await flushPromises()
    const context = document.querySelector<HTMLElement>('.t-dialog__ctx')!
    expect(context.style.display).not.toBe('none')
    shown.value = false
    await flushPromises()
    expect(closed).toHaveBeenCalledOnce()
    expect(context.style.display).toBe('none')
    expect(context.className).not.toContain('leave-active')
  } finally { view.unmount() }
})

it.each(motionOptions.dialogTransition)('uses %s for both newly mounted and toggled PageDialogs in the app', async mode => {
  const style = document.createElement('style')
  style.textContent = dialogCss + '\n' + motionCss
  document.head.append(style)
  const shown = ref(false)
  useWorkspaceOptions().update({dialogTransition:mode})
  const page = defineComponent(() => () => h('div', [
    shown.value && h(PageDialog, { modelValue:true, class:'direct', title:'Details' }),
    h(PageDialog, { modelValue:shown.value, class:'managed', title:'Preview' }),
  ]))
  const view = mount(App, { attachTo:document.body, global:{ plugins:[getActivePinia()!], stubs:{ RouterView:page, transition:false } } })
  try {
    await flushPromises()
    shown.value = true
    await flushPromises()
    for (const kind of ['direct','managed']) {
      const panel = document.querySelector<HTMLElement>('.t-dialog.'+kind)!
      const overlay = panel.closest('.t-dialog__ctx')!
      const mask = overlay.querySelector('.t-dialog__mask')!
      if (mode === 'none') {
        expect(getComputedStyle(panel).animation).toBe('none')
        expect(getComputedStyle(mask).animation).toBe('none')
      } else {
        expect(getComputedStyle(panel).animationName).toBe('dialog-' + (mode==='native' ? 'drop' : mode) + '-in')
        expect(getComputedStyle(mask).animationName).toBe('dialog-mask-in')
      }
    }
    useWorkspaceOptions().update({motionEnabled:false})
    await nextTick()
    expect(getComputedStyle(document.querySelector('.t-dialog.direct')!).animation).toBe('none')
  } finally { view.unmount(); style.remove() }
})

it('restores page and dialog effects together without losing the selected presets', async () => {
  const {view} = await mountWorkspace()
  const settings = useWorkspaceOptions()
  try {
    settings.update({ pageTransition:'slide-left', dialogTransition:'spring', themeTransition:'fade' })
    for (const enabled of [true,false,true]) {
      settings.update({ motionEnabled:enabled })
      await nextTick()
      expect(view.get('#workspace-content').attributes('data-page-transition')).toBe(enabled ? 'slide-left' : undefined)
      expect(document.documentElement.classList.contains('motion-off')).toBe(!enabled)
      expect(readLayout()).toMatchObject({pageTransition:'slide-left',dialogTransition:'spring',themeTransition:'fade'})
      expect(view.getComponent(TConfigProvider).props('globalConfig')?.animation?.exclude)
        .toEqual(enabled ? [] : ['fade','expand','ripple'])
    }
  } finally { view.unmount() }
})

it('applies all motion presets from the palette, disables them together and restores local defaults', async () => {
  const { view } = await mountWorkspace()
  const root = document.documentElement
  const workspace = useWorkspaceOptions()
  try {
    await view.get('.preference-trigger').trigger('click')
    await flushPromises()
    const selects = view.findAllComponents(TSelect).filter(select => select.element.closest('.motion-option'))
    expect(selects).toHaveLength(3)
    for (const [i, field] of (Object.keys(motionOptions) as (keyof typeof motionOptions)[]).entries()) {
      const select = selects[i]
      expect(select.attributes('aria-label')).toBe(t('motion.' + field))
      expect(select.props('options')).toEqual(motionOptions[field].map(value => ({ value, label:t('motion.' + value) })))
      for (const value of motionOptions[field]) {
        select.vm.$emit('change', value)
        await nextTick()
        expect(workspace.preferences[field]).toBe(value)
        expect(readLayout()[field]).toBe(value)
        if (field === 'pageTransition') {
          expect(view.get('#workspace-content').attributes('data-page-transition')).toBe(value === 'none' ? undefined : value)
        } else expect(root.dataset[field]).toBe(value)
        if (field === 'dialogTransition') {
          expect(view.getComponent(TConfigProvider).props('globalConfig')?.animation?.exclude).toEqual(value === 'none' ? ['fade'] : [])
        }
      }
    }
    const toggle = document.querySelector<HTMLElement>('.motion-preferences .t-switch')!
    toggle.click()
    await nextTick()
    expect(root.classList.contains('motion-off')).toBe(true)
    expect(selects.every(item => item.props('disabled'))).toBe(true)
    expect(view.getComponent(TConfigProvider).props('globalConfig')?.animation?.exclude).toEqual(['fade','expand','ripple'])
    expect(readLayout()).toMatchObject({motionEnabled:false,pageTransition:'none',dialogTransition:'none',themeTransition:'fade'})
    document.querySelector<HTMLButtonElement>('.t-drawer__footer button')!.click()
    await nextTick()
    expect(readLayout()).toEqual(defaults)
    expect(root.classList.contains('motion-off')).toBe(false)
    expect(root.dataset.dialogTransition).toBe('scale')
    expect(root.dataset.themeTransition).toBe('circle')
    expect(http.mock.calls.some(([url]) => url.includes('/account/preferences'))).toBe(false)
  } finally { view.unmount() }
  expect(root.dataset.dialogTransition).toBeUndefined()
  expect(root.dataset.themeTransition).toBeUndefined()
})

it('isolates motion per tenant and account, restores from storage and rejects invalid preset names', async () => {
  const custom = {motionEnabled:false, pageTransition:'fade-up', dialogTransition:'scale', themeTransition:'fade'} as const
  localStorage.setItem(key,JSON.stringify(custom))
  const session = useSessionStore()
  const layout = useWorkspaceOptions()
  expect(layout.preferences).toMatchObject(custom)
  session.current = {userId:'7',tenant:{id:'9'}} as Identity
  expect(layout.preferences).toEqual(defaults)
  layout.update({dialogTransition:'spring'})
  session.current = {userId:'6',tenant:{id:'8'}} as Identity
  expect(layout.preferences).toEqual(defaults)
  session.current = {userId:'7',tenant:{id:'8'}} as Identity
  expect(layout.preferences).toMatchObject(custom)
  localStorage.setItem(key, JSON.stringify({motionEnabled:'false',pageTransition:'bad',dialogTransition:'bad',themeTransition:'bad'}))
  window.dispatchEvent(new StorageEvent('storage',{key}))
  expect(layout.preferences).toEqual(defaults)
  expect(http).not.toHaveBeenCalled()
})

it('respects system reduced motion without overwriting the saved choices', async () => {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches:query.includes('prefers-reduced-motion'), addEventListener() {}, removeEventListener() {},
  }))
  localStorage.setItem(key, JSON.stringify({...defaults,dialogTransition:'spring'}))
  const { view } = await mountWorkspace()
  try {
    await nextTick()
    expect(document.documentElement.classList.contains('motion-off')).toBe(true)
    expect(view.get('#workspace-content').attributes('data-page-transition')).toBeUndefined()
    expect(readLayout().motionEnabled).toBe(true)
    expect(readLayout().dialogTransition).toBe('spring')
  } finally { view.unmount() }
  expect(document.documentElement.classList.contains('motion-off')).toBe(false)
})

it('constrains the header at 390px even while the desktop markup is still mounted', async () => {
  // 保留桌面上的 matchMedia 状态，只应用 390px 命中的断点，模拟 resize 通知发出前的首帧。
  vi.stubGlobal('matchMedia', () => ({matches:false,addEventListener(){},removeEventListener(){}}))
  const { view } = await mountWorkspace('devtools.codegen.title')
  const style = document.createElement('style')
  try {
    const css = compileStyle({ filename:'workspace.css', source:workspaceCss, id:'mobile' }).rawResult!.root
    css.walkAtRules('media', rule => {
      const max = rule.params.match(/^\(max-width:\s*(\d+)px\)$/)
      if (max && 390 <= Number(max[1]) && rule.nodes) rule.replaceWith(...rule.nodes)
      else rule.remove()
    })
    style.textContent = css.toString()
    document.head.append(style)
    await flushPromises()
    expect(view.find('.open-navigation').exists()).toBe(false)
    const cssFor = (selector:string) => getComputedStyle(view.get(selector).element)
    expect(cssFor('.workspace').transition).toBe('none')
    expect(cssFor('.workspace').overflowX).toBe('clip')
    expect(cssFor('.workspace-header').overflow).toBe('clip')
    expect(view.find('.workspace-header > .brand').exists()).toBe(false)
    expect(cssFor('.workspace-breadcrumb').flexShrink).toBe('1')
    expect(cssFor('.workspace-tools .icon-button').inlineSize).toBe('28px')
    expect(cssFor('.crumb[aria-current] > span').whiteSpace).toBe('normal')
    expect(cssFor('.workspace-tools .appearance-controls').gap).toBe('0px')
    expect(cssFor('.workspace-tools .account-toggle').marginInlineStart).toBe('0px')
    expect(cssFor('.workspace-tools .account-toggle').transitionProperty).toMatch(/^color,\s*background-color,\s*border-color,\s*box-shadow$/)
  } finally { style.remove(); view.unmount() }
})

it.each([false,true])('toggles browser fullscreen from the desktop header only and follows external exit (mobile=%s)', async mobile => {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches:mobile && query.includes('900px'), addEventListener() {}, removeEventListener() {},
  }))
  const root = document.documentElement
  let current: Element | null = null
  function setCurrent(element: Element | null) {
    current = element
    document.dispatchEvent(new Event('fullscreenchange'))
  }
  const enter = vi.fn(async () => setCurrent(root))
  const exit = vi.fn(async () => setCurrent(null))
  Object.defineProperties(document, {
    fullScreen:{ configurable:true, get:() => !!current },
    fullscreenElement:{ configurable:true, get:() => current },
    exitFullscreen:{ configurable:true, value:exit },
  })
  Object.defineProperty(root, 'requestFullscreen', {configurable:true, value:enter})
  const { view } = await mountWorkspace()
  try {
    await flushPromises()
    expect(view.find('.fullscreen-trigger').exists()).toBe(!mobile)
    if (mobile) return
    const button = view.get('.fullscreen-trigger')
    expect(button.attributes('aria-label')).toBe(t('workspace.fullscreen'))
    await button.trigger('click')
    await flushPromises()
    expect(enter).toHaveBeenCalledOnce()
    expect(button.attributes('aria-label')).toBe(t('workspace.exitFullscreen'))
    await button.trigger('click')
    await flushPromises()
    expect(exit).toHaveBeenCalledOnce()
    expect(button.attributes('aria-pressed')).toBe('false')
    await button.trigger('click')
    await flushPromises()
    setCurrent(null)
    await nextTick()
    expect(button.attributes('aria-label')).toBe(t('workspace.fullscreen'))
    expect(http).not.toHaveBeenCalled()
  } finally {
    view.unmount()
    for (const key of ['fullScreen','fullscreenElement','exitFullscreen']) Reflect.deleteProperty(document,key)
    Reflect.deleteProperty(root,'requestFullscreen')
  }
})

it.each(['zh-CN','en-US'])('lays out the full account label and all-device action without the default 100px limit (%s)', async code => {
  const previous = localeState.code
  localeState.code = code
  const session = useSessionStore()
  const tenant = '杭州澄海文化展览运营中心 · chenghai_expo'
  session.current = { ...session.current!, logoutMode:'BOTH', realName:'Alex',
    tenant:{...session.current!.tenant, name:tenant} }
  const style = document.createElement('style')
  style.textContent = [dropdownCss, controlsCss, workspaceCss].join('\n')
  document.head.append(style)
  const { view } = await mountWorkspace()
  try {
    const dropdowns = view.findAllComponents(TDropdown)
    expect(dropdowns).toHaveLength(3)
    for (const menu of dropdowns) expect(menu.props('maxColumnWidth')).toBe('var(--lx-dropdown-width)')
    await openPopup(view.get('.account-toggle'), () => !!document.querySelector('.profile-identity'))
    const profile = document.querySelector<HTMLElement>('.profile-identity')!
    expect(profile.textContent).toContain(tenant)
    expect(getComputedStyle(profile).overflowWrap).toBe('anywhere')
    const menu = profile.closest('.t-dropdown__menu')!
    const label = Array.from(menu.querySelectorAll('.t-dropdown__item-text')).find(item => item.textContent === t('workspace.logoutAll'))!
    expect(label).toBeDefined()
    expect(label.textContent).toBe(code === 'en-US' ? 'Sign out on all devices' : '退出所有设备')
    const row = label.closest<HTMLElement>('.t-dropdown__item')!
    expect(row.style.maxWidth).toBe('var(--lx-dropdown-width)')
    expect(getComputedStyle(menu).maxWidth).toBe('320px')
    expect(getComputedStyle(row).maxWidth).toBe('320px')
    expect(getComputedStyle(label).whiteSpace).toBe('normal')
    expect(getComputedStyle(label).textOverflow).toBe('clip')
    expect(getComputedStyle(label).overflowWrap).toBe('anywhere')
  } finally { view.unmount(); style.remove(); localeState.code = previous }
})

it('uses one local appearance through logout, login page changes and sign-in without a preferences request', async () => {
  const session = useSessionStore()
  const user = { ...session.current!, tenantId:'8', originTenantId:'8', account:'alex', permissions:[] }
  session.current = user
  http.mockImplementation(async url => {
    if (url.startsWith('/api/v1/auth/tenant-branding')) return response({matched:true,tenantId:'8',title:'Workspace'})
    if (url.startsWith('/api/v1/auth/providers')) return response({providers:[]})
    if (url.startsWith('/api/v1/languages/active') || url === '/api/v1/menus/my') return response([])
    if (url === '/api/v1/auth/login') return response({accessToken:'test-session',refreshToken:'test-refresh',user})
    if (url === '/api/v1/auth/logout' || url === '/api/v1/dicts/all') return response({})
    throw new Error('Unexpected request ' + url)
  })
  const { view, router } = await mountWorkspace()
  try {
    await flushPromises()
    await view.get('.workspace-tools .mode-trigger').trigger('click')
    await view.get('.preference-trigger').trigger('click')
    await flushPromises()
    document.querySelector<HTMLButtonElement>('.theme-inline [data-theme-key=green]')!.click()
    await nextTick()
    expect(readLoginAppearance()).toEqual({theme:'green',mode:'dark'})
    view.getComponent({name:'WorkspacePreferences'}).vm.$emit('update:modelValue',false)
    await flushPromises()
    await view.get('.account-toggle').trigger('click')
    await flushPromises()
    const menu = view.findAllComponents(TDropdown).find(item => item.find('.account-toggle').exists())!
    const signOut = menu.props('options')!.find(item => item.content === t('common.logout'))!
    signOut.onClick!(signOut.value,{e:new MouseEvent('click')})
    await vi.waitFor(() => expect(view.find('.login-screen').exists()).toBe(true))
    await flushPromises()
    expect(view.get('.login-screen').attributes()).toMatchObject({'data-theme':'green','data-mode':'dark'})
    await view.get('.login-utilities .mode-trigger').trigger('click')
    await view.get('.login-utilities .theme-trigger').trigger('click')
    document.querySelector<HTMLButtonElement>('.theme-chooser [data-theme-key=sky]')!.click()
    await flushPromises()
    const chosen = { theme:'sky',mode:'light' }
    expect(readLoginAppearance()).toEqual(chosen)
    await view.get('#login-username').setValue(user.account)
    await view.get('#login-password').setValue('sample')
    await view.get('.login-form').trigger('submit')
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/home'))
    await flushPromises()
    expect(appearance).toMatchObject(chosen)
    expect(readLoginAppearance()).toEqual(chosen)
    window.dispatchEvent(new Event('beforeunload'))
    window.dispatchEvent(new Event('pagehide'))
    await flushPromises()
    expect(http.mock.calls.map(([url]) => url)).not.toContain('/api/v1/account/preferences')
  } finally { view.unmount() }
})

it.each([false, true])('syncs the header density menu with the drawer, component size and local storage (mobile=%s)', async mobile => {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches:mobile && query.includes('900px'), addEventListener() {}, removeEventListener() {},
  }))
  localStorage.setItem(key, JSON.stringify({tableDensity:'RELAXED'}))
  const { view } = await mountWorkspace()
  try {
    await flushPromises()
    expect(document.documentElement.dataset.density).toBe('RELAXED')
    expect(view.find('.open-navigation').exists()).toBe(mobile)
    const menu = view.findAllComponents(TDropdown).find(item => item.find('.density-trigger').exists())!
    const trigger = menu.get('button')
    expect(menu.props('trigger')).toBe('click')
    expect(menu.findComponent(LineHeight).exists()).toBe(true)
    expect(trigger.attributes('aria-label')).toBe(t('workspace.tableDensity'))
    expect(trigger.find('svg').exists()).toBe(true)
    await trigger.trigger('click')
    await flushPromises()
    const choices = () => menu.props('options')!
    const selected = () => choices().filter(item => item.active).map(item => item.value)
    expect(choices().map(item => item.content)).toEqual(['COMPACT','DEFAULT','RELAXED'].map(value => t('workspace.' + value)))
    expect(selected()).toEqual(['RELAXED'])
    expect(http).not.toHaveBeenCalled()
    choices()[0].onClick!(choices()[0].value,{e:new MouseEvent('click')})
    await flushPromises()
    expect(document.documentElement.dataset.density).toBe('COMPACT')
    expect(view.getComponent(TConfigProvider).props('globalConfig')).toBeDefined()
    expect(trigger.attributes('aria-description')).toBe(t('workspace.COMPACT'))
    expect(selected()).toEqual(['COMPACT'])
    expect(view.findAllComponents(TRadioGroup)).toHaveLength(0)
    expect(readLayout().tableDensity).toBe('COMPACT')
    await view.get('.preference-trigger').trigger('click')
    await flushPromises()
    const group = view.findAllComponents(TRadioGroup).find(item => item.attributes('aria-label') === t('workspace.tableDensity'))!
    const controls = group.findAll<HTMLInputElement>('input[type=radio]')
    expect(controls.map(input => input.element.checked)).toEqual([true,false,false])
    await group.findAll('label')[1].trigger('click')
    await flushPromises()
    expect(selected()).toEqual(['DEFAULT'])
    expect(view.getComponent(TConfigProvider).props('globalConfig')).toBeDefined()
    expect(readLayout().tableDensity).toBe('DEFAULT')
    expect(http).not.toHaveBeenCalled()
  } finally { view.unmount() }
})


it('applies local density to the entire app, including form controls, tables and pagination', async () => {
  const page = defineComponent({
    setup: () => () => h('main', [
      h(TForm, () => h(TFormItem, () => [h(TButton), h(TInput), h(TSelect)])),
      h(AdaptiveTable, { data: [] }),
      h(ListPagination, { total: 60, page: 1, size: 20 }),
    ]),
  })
  localStorage.setItem(key, JSON.stringify({tableDensity:'RELAXED'}))
  const workspace = useWorkspaceOptions()
  const view = mount(App, { global: { plugins: [getActivePinia()!], stubs: { RouterView: page } } })
  function checkSize(density: string, size: number) {
    expect(document.documentElement.dataset.density).toBe(density)
    expect(view.getComponent(TConfigProvider).props('globalConfig')).toBeDefined()
    expect(view.get('.t-table').isVisible()).toBe(true)
    expect(view.get('.t-pagination').isVisible()).toBe(true)
    for (const control of ['.t-button', '.t-input', '.t-select']) expect(view.get(control).isVisible()).toBe(true)
    const css = tokens.match(new RegExp(density === 'DEFAULT' ? ':root\\[theme-mode\\]\\s*\\{[^}]*' : ':root\\[data-density=' + density + '\\]\\s*\\{[^}]*'))?.[0]
    expect(css).toMatch(new RegExp('--td-comp-size-m:\\s*' + size + 'px'))
  }
  try {
    await flushPromises()
    checkSize('RELAXED', 36)
    expect(view.get('.t-table').classes()).not.toContain('t-table--striped')
    workspace.update({ tableDensity: 'COMPACT', tableStripe: true })
    await nextTick()
    expect(view.get('.t-table').classes()).toContain('t-table--striped')
    checkSize('COMPACT', 28)
    expect(readLayout().tableDensity).toBe('COMPACT')
    workspace.reset()
    await nextTick()
    checkSize('DEFAULT', 32)
    expect(view.get('.t-table').classes()).not.toContain('t-table--striped')
    expect(readLayout()).toEqual(defaults)
    expect(http).not.toHaveBeenCalled()
  } finally { view.unmount() }
  expect(document.documentElement.dataset.density).toBeUndefined()
})

it('saves all layout choices immediately, restores them on reload and isolates other tenants', () => {
  const session = useSessionStore()
  const user = session.current!
  const layout = useWorkspaceOptions()
  expect(layout.preferences).toEqual(defaults)
  expect(readLayout()).toBeNull()
  layout.update({layoutMode:'classic', tabStyle:'CHROME', darkSidebar:true})
  layout.update({contentWidth:'FIXED', tableDensity:'RELAXED', sidebarCollapsed:true, tableStripe:true})
  expect(readLayout()).toEqual(saved)
  changeAppearance({theme:'sky',mode:'dark'})
  session.current = { ...user, tenant:{...user.tenant,id:'other'} }
  expect(layout.preferences).toEqual(defaults)
  layout.update({layoutMode:'top'})
  session.current = null
  expect(layout.preferences).toEqual(defaults)
  expect(readLoginAppearance()).toEqual({theme:'sky',mode:'dark'})
  const pinia = createPinia()
  useSessionStore(pinia).current = user
  expect(useWorkspaceOptions(pinia).preferences).toEqual(saved)
  disposePinia(pinia)
  expect(http).not.toHaveBeenCalled()
})

it('resets the active workspace, both appearance fields and the sidebar from the drawer', async () => {
  localStorage.setItem(key, JSON.stringify(saved))
  changeAppearance({theme:'purple',mode:'dark'})
  const { view } = await mountWorkspace()
  try {
    await view.get('.preference-trigger').trigger('click')
    await flushPromises()
    document.querySelector<HTMLButtonElement>('.t-drawer__footer button')!.click()
    await flushPromises()
    expect(readLoginAppearance()).toEqual(DEFAULT_LOGIN_APPEARANCE)
    expect(appearance).toMatchObject(DEFAULT_LOGIN_APPEARANCE)
    expect(readLayout()).toEqual(defaults)
    expect(view.get('.workspace').classes()).not.toContain('workspace-rail')
    expect(document.documentElement.dataset.density).toBe('DEFAULT')
    expect(http).not.toHaveBeenCalled()
  } finally { view.unmount() }
})

it('validates stored choices individually and applies storage events only for this workspace', async () => {
  localStorage.setItem(key, JSON.stringify({layoutMode:'top', tableDensity:'invalid', darkSidebar:'false', sidebarCollapsed:1}))
  const workspace = useWorkspaceOptions()
  expect(workspace.preferences).toEqual({...defaults,layoutMode:'top'})
  await nextTick()
  localStorage.setItem(key, JSON.stringify(saved))
  window.dispatchEvent(new StorageEvent('storage',{key:'another-key'}))
  expect(workspace.preferences.layoutMode).toBe('top')
  window.dispatchEvent(new StorageEvent('storage',{key}))
  expect(workspace.preferences).toEqual(saved)
  localStorage.setItem(key, '{')
  window.dispatchEvent(new StorageEvent('storage',{key}))
  expect(workspace.preferences).toEqual(defaults)
  expect(http).not.toHaveBeenCalled()
})

it('keeps controls usable when the browser disallows local storage without falling back to a server', () => {
  vi.spyOn(Storage.prototype,'getItem').mockImplementation(() => { throw new Error('unavailable') })
  vi.spyOn(Storage.prototype,'setItem').mockImplementation(() => { throw new Error('unavailable') })
  const workspace = useWorkspaceOptions()
  expect(workspace.preferences).toEqual(defaults)
  workspace.update(saved)
  changeAppearance({theme:'sky',mode:'dark'})
  expect(workspace.preferences).toEqual(saved)
  expect(appearance).toMatchObject({theme:'sky',mode:'dark'})
  workspace.reset()
  expect(appearance).toMatchObject(DEFAULT_LOGIN_APPEARANCE)
  expect(workspace.preferences).toEqual(defaults)
  expect(http).not.toHaveBeenCalled()
})
