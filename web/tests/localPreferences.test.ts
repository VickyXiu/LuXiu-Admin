import { mockTransport } from './mockTransport'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick } from 'vue'
import { createPinia, disposePinia, getActivePinia, setActivePinia } from 'pinia'
import { ElButton, ElConfigProvider, ElDropdown, ElDropdownItem, ElForm, ElFormItem, ElInput, ElSegmented, ElSelect } from 'element-plus'
import { flushPromises, mount } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import App from '../src/App.vue'
import AdminLayout from '../src/layout/AdminLayout.vue'
import AccountLoginPage from '../src/modules/identity/pages/AccountLoginPage.vue'
import { t } from '../src/modules/localization/messages'
import { LineHeight } from '../src/modules/menu/offlineIcons'
import ListPagination from '../src/components/ListPagination.vue'
import AdaptiveTable from '../src/components/AdaptiveTable'
import { appearance, changeAppearance } from '../src/appearance/useAppearance'
import { DEFAULT_LOGIN_APPEARANCE, readLoginAppearance } from '../src/appearance/preferences'
import { motionOptions, useWorkspaceOptions } from '../src/layout/useWorkspaceOptions'
import { useSessionStore, type Identity } from '../src/modules/identity/stores/sessionStore'
import { loadApiConfiguration, setAccessToken } from '../src/utils/apiClient'

const http = vi.fn<(url: string, init: RequestInit) => Promise<Response>>()
const response = (data: unknown) => Response.json({ code:'OK', data })
const key = 'luxiu:workspace:["7","8"]'
const defaults = {
  layoutMode:'SIDE', tabStyle:'CARD', contentWidth:'FLUID', tableDensity:'DEFAULT',
  darkSidebar:false, sidebarCollapsed:false, tableStripe:false,
  motionEnabled:true, pageTransition:'fade-slide', dialogTransition:'native', themeTransition:'circle',
}
const saved = {
  layoutMode:'MIX', tabStyle:'CHROME', contentWidth:'FIXED', tableDensity:'RELAXED',
  darkSidebar:true, sidebarCollapsed:true, tableStripe:true,
  motionEnabled:true, pageTransition:'fade-slide', dialogTransition:'native', themeTransition:'circle',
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

async function mountWorkspace() {
  const router = createRouter({ history:createMemoryHistory(), routes:[
    { path:'/login', component:AccountLoginPage },
    { path:'/', component:AdminLayout, children:[{ path:'home', component:{render:() => null} }] },
  ] })
  await router.push('/home')
  const view = mount(App, { attachTo:document.body, global:{ plugins:[getActivePinia()!,router], stubs:{
    WorkspaceSidebar:true, PendingBar:true, InboxLink:true, PageFinder:true,
    TenantSwitcher:true, BrandWatermark:true,
  } } })
  return { view, router }
}

it('applies all motion presets from the palette, disables them together and restores local defaults', async () => {
  const { view } = await mountWorkspace()
  const root = document.documentElement
  const workspace = useWorkspaceOptions()
  try {
    await view.get('.preference-trigger').trigger('click')
    await flushPromises()
    const selects = view.findAllComponents(ElSelect).filter(select => select.element.closest('.motion-option'))
    expect(selects).toHaveLength(3)
    for (const [i, field] of (Object.keys(motionOptions) as (keyof typeof motionOptions)[]).entries()) {
      const select = selects[i]
      expect(select.props('ariaLabel')).toBe(t('motion.' + field))
      expect(select.props('options')).toEqual(motionOptions[field].map(value => ({ value, label:t('motion.' + value) })))
      for (const value of motionOptions[field]) {
        select.vm.$emit('change', value)
        await nextTick()
        expect(workspace.preferences[field]).toBe(value)
        expect(readLayout()[field]).toBe(value)
        if (field !== 'pageTransition') expect(root.dataset[field]).toBe(value)
      }
    }
    const toggle = document.querySelector<HTMLElement>('.motion-preferences .el-switch')!
    toggle.click()
    await nextTick()
    expect(root.classList.contains('motion-off')).toBe(true)
    expect(selects.every(item => item.props('disabled'))).toBe(true)
    expect(readLayout()).toMatchObject({motionEnabled:false,pageTransition:'none',dialogTransition:'none',themeTransition:'fade'})
    document.querySelector<HTMLButtonElement>('.el-drawer__footer button')!.click()
    await nextTick()
    expect(readLayout()).toEqual(defaults)
    expect(root.classList.contains('motion-off')).toBe(false)
    expect(root.dataset.dialogTransition).toBe('native')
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
    expect(readLayout().motionEnabled).toBe(true)
    expect(readLayout().dialogTransition).toBe('spring')
  } finally { view.unmount() }
  expect(document.documentElement.classList.contains('motion-off')).toBe(false)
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

it('uses one local appearance through logout, login page changes and sign-in without a preferences request', async () => {
  const session = useSessionStore()
  const user = { ...session.current!, account:'alex', permissions:[] }
  session.current = user
  http.mockImplementation(async url => {
    if (url.startsWith('/api/v1/auth/tenant-branding')) return response({matched:true,tenantId:'8',title:'Workspace'})
    if (url.startsWith('/api/v1/auth/providers')) return response({providers:[]})
    if (url.startsWith('/api/v1/languages/active') || url === '/api/v1/menus/my') return response([])
    if (url === '/api/v1/auth/login') return response({accessToken:'test-session',user})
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
    const signOut = view.findAllComponents(ElDropdownItem).find(item => item.text() === t('common.logout'))!
    await signOut.get('[role=menuitem]').trigger('click')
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
    const menu = view.findAllComponents(ElDropdown).find(item => item.find('.density-trigger').exists())!
    const trigger = menu.get('button')
    expect(menu.props('trigger')).toBe('click')
    expect(menu.getComponent(ElButton).props('icon')).toBe(LineHeight)
    expect(trigger.attributes('aria-label')).toBe(t('workspace.tableDensity'))
    expect(trigger.find('svg').exists()).toBe(true)
    await trigger.trigger('click')
    await flushPromises()
    const choices = () => menu.findAllComponents(ElDropdownItem)
    const selected = () => choices().filter(item => item.find('.density-check').exists()).map(item => item.props('command'))
    expect(choices().map(item => item.text())).toEqual(['COMPACT','DEFAULT','RELAXED'].map(value => t('workspace.' + value)))
    expect(selected()).toEqual(['RELAXED'])
    expect(http).not.toHaveBeenCalled()
    await choices()[0].get('[role=menuitem]').trigger('click')
    await flushPromises()
    expect(document.documentElement.dataset.density).toBe('COMPACT')
    expect(view.getComponent(ElConfigProvider).props('size')).toBe('small')
    expect(trigger.attributes('aria-description')).toBe(t('workspace.COMPACT'))
    expect(selected()).toEqual(['COMPACT'])
    expect(view.findAllComponents(ElSegmented)).toHaveLength(0)
    expect(readLayout().tableDensity).toBe('COMPACT')
    await view.get('.preference-trigger').trigger('click')
    await flushPromises()
    const group = view.findAllComponents(ElSegmented).find(item => item.attributes('aria-label') === t('workspace.tableDensity'))!
    const controls = group.findAll<HTMLInputElement>('input[type=radio]')
    expect(controls.map(input => input.element.checked)).toEqual([true,false,false])
    controls[1].element.click()
    await nextTick()
    expect(selected()).toEqual(['DEFAULT'])
    expect(view.getComponent(ElConfigProvider).props('size')).toBe('default')
    expect(readLayout().tableDensity).toBe('DEFAULT')
    expect(http).not.toHaveBeenCalled()
  } finally { view.unmount() }
})

it('applies local density to the entire app, including form controls, tables and pagination', async () => {
  const page = defineComponent({
    setup: () => () => h('main', [
      h(ElForm, () => h(ElFormItem, () => [h(ElButton), h(ElInput), h(ElSelect)])),
      h(AdaptiveTable, { data: [] }),
      h(ListPagination, { total: 60, page: 1, size: 20 }),
    ]),
  })
  localStorage.setItem(key, JSON.stringify({tableDensity:'RELAXED'}))
  const workspace = useWorkspaceOptions()
  const view = mount(App, { global: { plugins: [getActivePinia()!], stubs: { RouterView: page } } })
  function checkSize(density: string, size: string) {
    expect(document.documentElement.dataset.density).toBe(density)
    expect(view.getComponent(ElConfigProvider).props('size')).toBe(size)
    for (const control of ['el-button', 'el-input', 'el-select', 'el-table', 'el-pagination']) {
      const classes = view.get('.' + control).classes()
      if (size === 'default') {
        expect(classes).not.toContain(control + '--large')
        expect(classes).not.toContain(control + '--small')
      } else expect(classes).toContain(control + '--' + size)
    }
  }
  try {
    await flushPromises()
    checkSize('RELAXED', 'large')
    expect(view.get('.el-table').classes()).not.toContain('el-table--striped')
    workspace.update({ tableDensity: 'COMPACT', tableStripe: true })
    await nextTick()
    expect(view.get('.el-table').classes()).toContain('el-table--striped')
    checkSize('COMPACT', 'small')
    expect(readLayout().tableDensity).toBe('COMPACT')
    workspace.reset()
    await nextTick()
    checkSize('DEFAULT', 'default')
    expect(view.get('.el-table').classes()).not.toContain('el-table--striped')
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
  layout.update({layoutMode:'MIX', tabStyle:'CHROME', darkSidebar:true})
  layout.update({contentWidth:'FIXED', tableDensity:'RELAXED', sidebarCollapsed:true, tableStripe:true})
  expect(readLayout()).toEqual(saved)
  changeAppearance({theme:'sky',mode:'dark'})
  session.current = { ...user, tenant:{...user.tenant,id:'other'} }
  expect(layout.preferences).toEqual(defaults)
  layout.update({layoutMode:'TOP'})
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
    document.querySelector<HTMLButtonElement>('.el-drawer__footer button')!.click()
    await nextTick()
    expect(readLoginAppearance()).toEqual(DEFAULT_LOGIN_APPEARANCE)
    expect(appearance).toMatchObject(DEFAULT_LOGIN_APPEARANCE)
    expect(readLayout()).toEqual(defaults)
    expect(view.get('.workspace').classes()).not.toContain('workspace-rail')
    expect(document.documentElement.dataset.density).toBe('DEFAULT')
    expect(http).not.toHaveBeenCalled()
  } finally { view.unmount() }
})

it('validates stored choices individually and applies storage events only for this workspace', async () => {
  localStorage.setItem(key, JSON.stringify({layoutMode:'TOP', tableDensity:'invalid', darkSidebar:'false', sidebarCollapsed:1}))
  const workspace = useWorkspaceOptions()
  expect(workspace.preferences).toEqual({...defaults,layoutMode:'TOP'})
  await nextTick()
  localStorage.setItem(key, JSON.stringify(saved))
  window.dispatchEvent(new StorageEvent('storage',{key:'another-key'}))
  expect(workspace.preferences.layoutMode).toBe('TOP')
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
