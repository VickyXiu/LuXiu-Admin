import { afterEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { createRouter, createMemoryHistory, RouterView } from 'vue-router'
import { flushPromises, mount } from '@vue/test-utils'
import { defineComponent, h, nextTick } from 'vue'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { ApiError, request } from '../src/utils/apiClient'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import { provideActivity } from '../src/modules/collaboration/composables/useActivity'
import { adminRoutes } from '../src/router/adminRouteRegistry'
import { activeTrail } from '../src/layout/navigation'
import RuntimeOverviewPage from '../src/modules/operations/pages/RuntimeOverviewPage.vue'
import brandSource from '../src/components/BrandLogo.vue?raw'
import AdminLayout from '../src/layout/AdminLayout.vue'
import { tabLabel, type WorkspaceTab } from '../src/layout/useWorkspaceTabs'
import WorkspaceTabs from '../src/layout/WorkspaceTabs.vue'
import { compileStyle } from 'vue/compiler-sfc'
import motionCss from '../src/assets/styles/motion.css?raw'
import workspaceCss from '../src/layout/workspace.css?raw'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import { selectOptions } from './controlQueries'
import PageFinder from '../src/layout/PageFinder.vue'
import TenantSwitcher from '../src/layout/TenantSwitcher.vue'
import ShortcutCard from '../src/modules/collaboration/components/ShortcutCard.vue'
import WorkspacePreferences from '../src/layout/WorkspacePreferences.vue'
import { Button as TButton, RadioGroup as TRadioGroup, Switch as TSwitch } from 'tdesign-vue-next'
import { Palette } from '../src/components/icons/offlineIcons'
import { readLoginAppearance } from '../src/appearance/preferences'
import WorkspaceSidebar from '../src/layout/WorkspaceSidebar.vue'
import TopMenuItems from '../src/layout/TopMenuItems.vue'
import { AppIcon } from 'tdesign-icons-vue-next'
import menuCss from 'tdesign-vue-next/es/menu/style/index.css?raw'
import ScreenLock from '../src/layout/ScreenLock.vue'
import MenuBadge from '../src/layout/MenuBadge.vue'
import { contextMenu } from '../src/layout/contextMenu'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(),
}))
afterEach(() => vi.restoreAllMocks())
it('remeasures the tab strip after the leaving tab is removed without Vue listener warnings', async () => {
  const warnings:string[] = []
  const router = createRouter({history:createMemoryHistory(), routes:[{path:'/:page',component:{}}]})
  const tabs:WorkspaceTab[] = []
  for (const path of ['/home','/roles']) {
    await router.push(path)
    tabs.push({
      route:router.currentRoute.value, serial:tabs.length+1, scroll:0, stale:false, mounting:false,
      state:{guards:new Set(), searches:{}, invalidate:vi.fn(), finish:async()=>{}},
    })
  }
  const view = mount(WorkspaceTabs, {
    attachTo:document.body, props:{tabs, active:tabs[0]},
    global:{stubs:{transition:false, 'transition-group':false}, config:{warnHandler:message=>warnings.push(message)}},
  })
  try {
    const track = view.get('.sheet-track').element
    Object.defineProperty(track, 'offsetWidth', {get:()=>track.children.length*160})
    Object.defineProperty(view.get('.tab-window').element, 'clientWidth', {value:220})
    window.dispatchEvent(new Event('resize'))
    await nextTick()
    expect(view.find('.tab-next').exists()).toBe(true)
    await view.setProps({tabs:tabs.slice(0,1)})
    await vi.waitFor(() => {
      expect(track.children).toHaveLength(1)
      expect(view.find('.tab-next').exists()).toBe(false)
    })
    expect(warnings).toEqual([])
  } finally { view.unmount() }
})

it('keeps the session locked on password errors and unlocks only after successful verification', async () => {
  const pinia = createPinia()
  setActivePinia(pinia)
  const session = useSessionStore()
  session.current = {account:'Login',realName:'User',tenant:{id:'9'}} as Identity
  const router = createRouter({ history:createMemoryHistory(),routes:[{path:'/',component:{}}] })
  await router.push('/')
  const api = vi.mocked(request)
  api.mockRejectedValueOnce(new ApiError(403,{code:'LOCAL_PASSWORD_UNAVAILABLE'})).mockResolvedValueOnce(true)
  const dialog = HTMLDialogElement.prototype
  const showModal = vi.fn()
  Object.defineProperty(dialog, 'showModal', {configurable:true, value:showModal})
  const view = mount(ScreenLock,{props:{storageKey:'lock'},attachTo:document.body,global:{plugins:[router,pinia],stubs:{teleport:true}}})
  try {
    expect(showModal).toHaveBeenCalledOnce()
    expect(view.text()).toContain('Login')
    await view.get('input').setValue('example')
    await view.get('form').trigger('submit')
    await flushPromises()
    expect(view.get('.feedback-field [role=alert]').text()).toBe(t('error.LOCAL_PASSWORD_UNAVAILABLE'))
    expect(view.emitted('unlocked')).toBeUndefined()
    expect(view.get<HTMLInputElement>('input').element.value).toBe('')
    await view.get('input').setValue('again')
    await view.get('form').trigger('submit')
    await flushPromises()
    expect(api).toHaveBeenLastCalledWith('/account/verify-password',expect.objectContaining({ method:'POST',body:{password:'again'} }))
    expect(view.emitted('unlocked')).toEqual([['lock']])
    expect(session.current?.account).toBe('Login')
  } finally { view.unmount(); Reflect.deleteProperty(dialog,'showModal') }
})
it('propagates menu flags and hides empty live message and pending badges', async () => {
  const nodes = contextMenu(['/home','/messages'].map((routePath,i)=>({
    id:String(i),title:routePath,code:routePath,superAdminOnly:false,visible:true,menuType:'ROUTE',
    sortNo:i,routePath,keepAlive:true,affixTab:!i,
  })),true,()=>true)
  expect(nodes[0]).toMatchObject({keepAlive:true,affixTab:true})
  let activity!:ReturnType<typeof provideActivity>
  const host=mount(defineComponent({setup(){
    activity=provideActivity()
    return ()=>h('div',nodes.map(node=>h(MenuBadge,{node})))
  }}))
  expect(host.findAll('sup')).toHaveLength(0)
  activity.inboxBadge.value=7
  activity.pendingBadge.value=3
  await nextTick()
  expect(host.findAll('sup').map(el=>el.text())).toEqual(['3','7'])
  activity.inboxBadge.value=0
  await nextTick()
  expect(host.findAll('sup')).toHaveLength(1)
  host.unmount()
})

it('lists switchable companies without a host option, then returns to the original system from the managed company', async () => {
  const pinia = createPinia()
  const session = useSessionStore(pinia)
  const confirm = vi.fn().mockResolvedValue(true)
  const router = createRouter({ history:createMemoryHistory(), routes:[{ path:'/', component:{} }] })
  await router.push('/')
  const host = { userId:'2', realName:'Operator', isSuperAdmin:true, tenantId:'0', originTenantId:'0',
    tenant:{ id:'0', name:'System', code:'' }, canSwitchTenant:true } as Identity
  const branch = { id:'72', code:'branch', name:'Branch' }
  session.current = host
  const change = vi.spyOn(session,'changeTenant').mockImplementation(async id => {
    session.current = id === '0' ? host : { ...host, tenantId:branch.id, tenant:branch, actingTenant:branch }
    return session.current
  })
  vi.mocked(request).mockResolvedValueOnce([host.tenant,branch])
  const view = mount(TenantSwitcher, { props:{confirm}, global:{plugins:[pinia,router]}, attachTo:document.body })
  try {
    await view.get('.tenant-chip').trigger('click')
    await flushPromises()
    expect(request).toHaveBeenCalledWith('/tenants/switchable')
    const picker = view.getComponent(AdaptiveSelect)
    expect(picker.props('modelValue')).toBe('')
    expect(selectOptions(picker).map(item => item.value)).toEqual(['72'])
    picker.vm.$emit('update:modelValue','72')
    await nextTick()
    document.querySelector<HTMLButtonElement>('.t-dialog__footer .t-button--theme-primary')!.click()
    await flushPromises()
    const banner = view.get('.tenant-management-banner')
    expect(banner.get('[role=status]').text()).toContain(branch.name)
    expect(banner.get('button').text()).toBe(t('platform.exitImpersonation'))
    await banner.get('button').trigger('click')
    await flushPromises()
    expect(change.mock.calls.map(([id]) => id)).toEqual(['72','0'])
    expect(confirm).toHaveBeenCalledTimes(2)
    expect(view.get('.tenant-chip').text()).toBe(t('workspace.platform'))
  } finally { view.unmount() }
})

it.each([
  ['zh-CN',390], ['en-US',390], ['zh-CN',1920], ['en-US',1920],
] as const)('keeps the acting company, audit notice and return action in the sticky workspace header (%s, %i)', async (language,width) => {
  vi.stubGlobal('matchMedia',(query:string) => ({
    matches:query==='(max-width: 900px)' && width===390, media:query, addEventListener() {}, removeEventListener() {},
  }))
  const previous = localeState.code
  localeState.code = language
  const pinia = createPinia()
  const session = useSessionStore(pinia)
  const tenant = {id:'72',code:'branch',name:'杭州云栖会展服务有限公司'}
  session.current = {userId:'7',tenantId:tenant.id,tenant,actingTenant:tenant,originTenantId:'0',
    isSuperAdmin:true,canSwitchTenant:true,realName:'Operator',permissions:['role.view']} as Identity
  const router = createRouter({ history:createMemoryHistory(), routes:[
    {path:'/',component:AdminLayout,children:['home','roles'].map(path=>({path,component:{render:()=>null}}))},
  ] })
  await router.push('/home')
  const host = mount(RouterView,{attachTo:document.body,global:{plugins:[pinia,router],stubs:{
    WorkspaceSidebar:true,PendingBar:true,InboxLink:true,PageFinder:true,BrandWatermark:true,TDropdown:true,
  }}})
  try {
    for (const page of ['/home','/roles']) {
      if (router.currentRoute.value.path !== page) await router.push(page)
      await flushPromises()
      expect(host.find('.open-navigation').exists()).toBe(width===390)
      const banner = host.get('.workspace-top > .tenant-management-banner')
      expect(host.find('.workspace-tools .tenant-chip').exists()).toBe(false)
      expect(banner.get('[role=status]').text()).toContain(t('platform.impersonationBanner',{
        actor:t('platform.users.superAdmin') + ' · Operator',tenant:tenant.name,
      }))
      expect(banner.get('button').text()).toBe(t('platform.exitImpersonation'))
      expect(banner.find('button .t-icon').exists()).toBe(true)
    }
    session.current = {...session.current!,actingTenant:null,isSuperAdmin:false,canSwitchTenant:false}
    await nextTick()
    expect(host.find('.tenant-management-banner').exists()).toBe(false)
    expect(host.get('.workspace-tools .tenant-chip').text()).toBe(tenant.name)
  } finally { host.unmount(); localeState.code = previous; vi.unstubAllGlobals() }
})

it('only locks desktop scrolling and blocks Ctrl+K while a modal is actually visible', async () => {
  const pinia = createPinia()
  const session = useSessionStore(pinia)
  session.current = { canSwitchTenant:true, tenant:{ id:'9', name:'Alpha' } } as Identity
  const changeTenant = vi.spyOn(session, 'changeTenant').mockResolvedValue(undefined)
  const confirm = vi.fn().mockResolvedValue(true)
  vi.mocked(request).mockResolvedValueOnce([
    {id:'9',name:'Alpha',code:'alpha'}, {id:'10',name:'Beta',code:'beta'}, {id:'11',name:'Inactive',code:'offline',status:2},
  ])
  const router = createRouter({ history:createMemoryHistory(), routes:[{ path:'/', component:{} }] })
  await router.push('/')
  const style = document.createElement('style')
  const css = compileStyle({ filename:'workspace.css', source:workspaceCss, id:'desktop' }).rawResult!.root
  css.walkAtRules('media', rule => {
    if (rule.params === 'screen and (width > 900px)' && rule.nodes) rule.replaceWith(...rule.nodes)
    else rule.remove()
  })
  style.textContent = css.toString()
  document.head.append(style)
  const view = mount(defineComponent(() => () => h('main', {class:'workspace-main'}, [
    h(PageFinder, { menu:[] }), h(TenantSwitcher, { confirm }), h(ShortcutCard, { shortcuts:[] }),
  ])), { attachTo:document.body, global:{ plugins:[pinia,router] } })
  const overflow = () => getComputedStyle(view.element).overflow
  const openFinder = () => document.querySelector('.jump-dialog:not([style*="display: none"])')
  const toggleFinder = async () => {
    window.dispatchEvent(new KeyboardEvent('keydown', { key:'k', ctrlKey:true, cancelable:true }))
    await flushPromises()
  }
  try {
    await flushPromises()
    expect(overflow()).toBe('auto')
    await view.get('.tenant-chip').trigger('click')
    await flushPromises()
    expect(overflow()).toBe('hidden')
    await toggleFinder()
    expect(openFinder()).toBeNull()
    const picker = view.getComponent(TenantSwitcher).getComponent(AdaptiveSelect)
    expect(picker.props()).toMatchObject({ modelValue:'9', filterable:true })
    expect(selectOptions(picker)[2]).toMatchObject({ label:'Inactive · offline', disabled:true })
    picker.vm.$emit('update:modelValue','10')
    await nextTick()
    document.querySelector<HTMLButtonElement>('.t-dialog__footer .t-button--theme-primary')!.click()
    await flushPromises()
    expect(confirm).toHaveBeenCalledOnce()
    expect(changeTenant).toHaveBeenCalledWith('10', expect.any(Function))
    expect(document.querySelector('.t-dialog__ctx[style*="display: none"] > .t-dialog__mask')).not.toBeNull()
    expect(overflow()).toBe('auto')
    await toggleFinder()
    expect(openFinder()).not.toBeNull()
    expect(overflow()).toBe('hidden')
    await toggleFinder()
    expect(overflow()).toBe('auto')
  } finally { view.unmount(); style.remove() }
})

it('edits each workspace choice from the drawer and restores defaults',async()=>{
  const view = mount(WorkspacePreferences,{props:{modelValue:true,preferences:{
    layoutMode:'split',tabStyle:'CARD',darkSidebar:false,contentWidth:'FLUID',tableDensity:'DEFAULT',sidebarCollapsed:false,tableStripe:false,
    motionEnabled:true, pageTransition:'fade-slide', dialogTransition:'native', themeTransition:'circle',
  }},attachTo:document.body})
  await flushPromises()
  try {
    const values=['classic','CHROME','FIXED','RELAXED']
    const groups=view.findAllComponents(TRadioGroup)
    expect(groups).toHaveLength(4)
    for (const group of groups) {
      expect(group.props()).toMatchObject({ theme:'button', variant:'default-filled' })
      expect(group.findAll('.t-radio-button').length).toBeGreaterThan(1)
      expect(group.findAll('.t-radio-group__bg-block')).toHaveLength(1)
      expect(group.findAll('input:checked')).toHaveLength(1)
    }
    groups.forEach((group,index)=>group.vm.$emit('change',values[index]))
    const switches = view.findAllComponents(TSwitch)
    expect(switches).toHaveLength(3)
    switches.forEach(control => control.vm.$emit('change',!control.props('value')))
    expect(view.emitted('change')).toEqual([[{layoutMode:'classic'}],[{tabStyle:'CHROME'}],[{contentWidth:'FIXED'}],[{tableDensity:'RELAXED'}],[{darkSidebar:true}],[{tableStripe:true}],[{motionEnabled:false}]])
    const motion = view.findAllComponents(AdaptiveSelect)
    expect(motion.map(control => control.props('modelValue'))).toEqual(['fade-slide','native','circle'])
    expect(selectOptions(motion[0]).map(item => item.value)).toContain('fade-up')
    motion[0].vm.$emit('change','fade-up')
    expect(view.emitted('change')?.at(-1)).toEqual([{ pageTransition:'fade-up' }])
    expect(motion[0].props('modelValue')).toBe('fade-slide')
    await view.setProps({ preferences:{ ...view.props('preferences'), motionEnabled:false, pageTransition:'fade-up' } })
    expect(motion[0].props('modelValue')).toBe('fade-up')
    expect(motion.every(control => control.props('disabled'))).toBe(true)
    document.querySelector<HTMLButtonElement>('.t-drawer__footer button')!.click()
    await nextTick()
    expect(view.emitted('reset')).toHaveLength(1)
  } finally {view.unmount()}
})

it('opens preferences from the offline palette and syncs the header and drawer mode controls', async () => {
  const pinia = createPinia()
  useSessionStore(pinia).current = { userId:'7', tenant:{id:'9'}, permissions:['role.view'] } as Identity
  const router = createRouter({ history:createMemoryHistory(), routes:[
    { path:'/', component:AdminLayout, children:[{ path:'home', component:{ render:() => null } }] },
  ] })
  vi.mocked(request).mockClear()
  await router.push('/home')
  const host = mount(RouterView, {attachTo: document.body, global:{plugins:[pinia, router], stubs:{
    WorkspaceSidebar:true, PendingBar:true, InboxLink:true, PageFinder:true,
    TenantSwitcher:true, BrandWatermark:true, TDropdown:true,
  }}})
  try {
    await flushPromises()
    const trigger = host.findAllComponents(TButton).find(button => button.classes('preference-trigger'))!
    expect(trigger.findComponent(Palette).exists()).toBe(true)
    const toggle = host.get('.workspace-tools .mode-trigger')
    expect(toggle.attributes('aria-label')).toBe(t('appearance.dark'))
    await toggle.trigger('click')
    expect(trigger.attributes('aria-expanded')).toBe('false')
    expect(document.documentElement.dataset.mode).toBe('dark')
    expect(readLoginAppearance().mode).toBe('dark')
    await trigger.trigger('click')
    await flushPromises()
    const modes = document.querySelectorAll<HTMLButtonElement>('.t-drawer .theme-inline .mode-options button')
    expect(modes[1].getAttribute('aria-pressed')).toBe('true')
    modes[0].click()
    await nextTick()
    expect(toggle.attributes('aria-pressed')).toBe('false')
    expect(document.documentElement.dataset.mode).toBe('light')
    expect(readLoginAppearance().mode).toBe('light')
    expect(request).not.toHaveBeenCalled()
  } finally { host.unmount() }
})

const navigationItems = [
  { key:'home', label:'工作台', icon:AppIcon, path:'/home' },
  { key:'org', label:'组织', icon:AppIcon, children:[
    { key:'users', label:'账号管理', icon:AppIcon, path:'/users' },
    { key:'roles', label:'角色管理', icon:AppIcon, path:'/roles' },
  ] },
]

function mountMenuStyles() {
  // 替换混色值以便 jsdom 检查真实菜单和传送浮层的 CSS 级联。各套色板的对比度另行验证。
  const style = document.createElement('style')
  style.textContent = [
    ':root { --accent:#125cbb; --td-comp-size-l:36px; --hair:#ccddee; }',
    menuCss, workspaceCss,
  ].join('\n').replaceAll('color-mix(in srgb, var(--ink) 78%, var(--muted))', '#505764')
    .replaceAll('color-mix(in srgb, var(--accent) 10%, transparent)', 'rgba(18,92,187,.1)')
    .replaceAll('color-mix(in srgb, var(--accent) 5%, transparent)', 'rgba(18,92,187,.05)')
    .replace(/:hover\b/g, '[data-hover]')
  document.head.append(style)
  return style
}

function expectMenuItem(row:Element, selected:boolean) {
  expect(row.querySelector('.nav-marker')).toBeNull()
  const icon = row.querySelector('.nav-symbol')!
  expect(getComputedStyle(icon).fontSize).toBe('16px')
  const css = getComputedStyle(row)
  expect(css.fontWeight).toBe(selected ? '600' : '400')
  expect(css.color).toBe(selected ? 'rgb(18, 92, 187)' : 'rgb(80, 87, 100)')
  expect(getComputedStyle(icon).color).toBe(css.color)
  expect(css.borderRadius).toBe('18px')
  if (selected) expect(css.backgroundColor).toBe('rgba(18, 92, 187, 0.1)')
  row.setAttribute('data-hover','')
  expect(getComputedStyle(row).backgroundColor).toBe(selected ? 'rgba(18, 92, 187, 0.1)' : 'rgba(18, 92, 187, 0.05)')
  row.removeAttribute('data-hover')
}

it.each(['classic','split','drawer'])('shares the compact active, hover and idle treatments in %s navigation', async layout => {
  const style = mountMenuStyles()
  const view = mount(WorkspaceSidebar, { attachTo:document.body, props:{
    nodes:navigationItems, path:'/users', mobile:layout==='drawer', split:layout==='split', rail:false, showing:true,
  } })
  try {
    await flushPromises()
    const sidebar = document.querySelector('.workspace-sidebar .sidebar-frame')!
    expect(getComputedStyle(sidebar.querySelector('.sidebar-brand')!).borderBlockEndWidth).toBe('1px')
    expectMenuItem(sidebar.querySelector('[aria-current=page]')!, true)
    expectMenuItem(sidebar.querySelector('[data-key=roles]')!, false)
    sidebar.querySelector<HTMLButtonElement>('[data-key=roles]')!.click()
    expect(view.emitted('navigate')).toEqual([['/roles']])
    if (layout==='drawer') expect(view.emitted('update:showing')).toEqual([[false]])
  } finally { view.unmount(); style.remove() }
})

it('keeps the selected capsule and the same item styles in the collapsed menu flyout and top dropdown', async () => {
  const style = mountMenuStyles()
  const props = { nodes:navigationItems, path:'/users' }
  const sidebar = mount(WorkspaceSidebar, { attachTo:document.body, props:{...props,rail:true,mobile:false} })
  const top = mount(TopMenuItems, { attachTo:document.body, props })
  try {
    await flushPromises()
    expectMenuItem(sidebar.get('.rail-root.active').element, true)
    expectMenuItem(sidebar.get('[data-key=home]').element, false)
    await sidebar.get('.t-submenu').trigger('mouseenter')
    const flyout = '.group-fly.t-is-opened'
    await vi.waitFor(() => expect(document.querySelector(flyout+' [aria-current=page]')).toBeTruthy())
    expectMenuItem(document.querySelector(flyout+' [aria-current=page]')!, true)
    expectMenuItem(document.querySelector(flyout+' [data-key=roles]')!, false)
    expectMenuItem(top.get('.t-menu > .t-menu__item').element, false)
    const group = top.get('.t-submenu')
    expectMenuItem(group.get('.t-menu__item').element, true)
    await group.trigger('mouseenter')
    const popup = '.t-is-head-menu .t-menu__popup.t-is-opened'
    await vi.waitFor(() => expect(document.querySelector(popup+' .t-menu__item.t-is-active')).toBeTruthy())
    const [current, other] = document.querySelectorAll<HTMLElement>(popup+' .t-menu__item')
    expectMenuItem(current, true)
    expectMenuItem(other, false)
    other.click()
    expect(top.emitted('choose')?.[0]).toEqual([navigationItems[1].children![1]])
  } finally { top.unmount(); sidebar.unmount(); style.remove() }
})

it('only wraps the full brand in the expanded classic sidebar and preserves collapse and home navigation', async () => {
  const brand = { title:'LuXiu 企业管理平台', logoUrl:'' }
  const view = mount(WorkspaceSidebar, {props:{ nodes:[], path:'/home', mobile:false, rail:false, brand }})
  try {
    expect(view.get('.classic-brand .brand-name.brand-wrap').text()).toBe(brand.title)
    expect(workspaceCss).toContain('[data-layout=classic]:not(.workspace-rail) { --side: clamp(')
    expect(workspaceCss).toMatch(/\.sidebar-brand\.classic-brand\s*\{[^}]*height: auto/)
    expect(brandSource).toMatch(/\.brand-name:not\(\.brand-wrap\)\s*\{[^}]*text-overflow: ellipsis/)
    await view.get('.home-logo').trigger('click')
    expect(view.emitted('navigate')).toEqual([['/home']])
    await view.setProps({rail:true})
    expect(view.find('.classic-brand, .brand-name').exists()).toBe(false)
    expect(view.find('.sidebar-toggle').exists()).toBe(true)
    await view.setProps({rail:false,brand:{ ...brand, title:'杭州澄海文化展览运营中心' }})
    expect(view.get('.brand-wrap').text()).toBe('杭州澄海文化展览运营中心')
    await view.setProps({split:true})
    expect(view.find('.classic-brand').exists()).toBe(false)
  } finally { view.unmount() }
})

it('keeps the operations menu and full trail when opening schema from the monitor or returning by tab', async () => {
  const pinia = createPinia()
  const session = useSessionStore(pinia)
  session.current = {userId:'23', tenantId:'0', isSuperAdmin:true, tenant:{id:'0'}, permissions:['ops.view']} as Identity
  const menu = (path:string, title:string) => ({
    id:path, title, code:path, menuType:'ROUTE' as const, routePath:'/'+path, superAdminOnly:false,
    visible:true, sortNo:1, keepAlive:true, affixTab:false,
  })
  session.menus = [menu('home','工作台'), {
    ...menu('operations','运维'), menuType:'GROUP', children:[menu('ops-monitor','运维监控')],
  }]
  const children = adminRoutes.filter(r => ['home','ops-monitor','ops-schema'].includes(r.path))
    .map(({path, name, meta}) => ({path, name, meta, component:path === 'ops-monitor' ? RuntimeOverviewPage : { render:()=>null }}))
  const router = createRouter({ history:createMemoryHistory(), routes:[{ path:'/', component:AdminLayout, children }] })
  await router.push('/ops-monitor')
  vi.mocked(request).mockResolvedValue({})
  const host = mount(RouterView,{attachTo:document.body,global:{plugins:[pinia,router],stubs:{
    WorkspacePreferences:true, PendingBar:true, InboxLink:true, PageFinder:true, TenantSwitcher:true,
    BrandWatermark:true, TDropdown:true, MonitorStats:true, FleetView:true,
  }}})
  try {
    await flushPromises()
    const title = t('operations.structure.title')
    const check = () => {
      expect(router.currentRoute.value.path).toBe('/ops-schema')
      expect(host.get('.domain-link[aria-pressed=true]').attributes('aria-label')).toBe('运维')
      expect(host.get('.domain-title').text()).toBe('运维')
      expect(host.get('.sidebar-scroll [aria-current=page]').attributes('data-key')).toBe('/ops-monitor')
      expect(host.findAll('.workspace-breadcrumb .crumb').map(n=>n.text())).toEqual(['运维','运维监控',title])
      expect(host.get('.sheet.chosen .sheet-name').text()).toBe(title)
    }
    await host.findAll('.heading-actions button').find(button=>button.text()===title)!.trigger('click')
    await flushPromises()
    check()
    await host.get('.sheet-name[data-path="/ops-monitor"]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/ops-monitor')
    expect(host.findAll('.workspace-breadcrumb .crumb').map(n=>n.text())).toEqual(['运维','运维监控'])
    await host.get('.sheet-name[data-path="/ops-schema"]').trigger('click')
    await flushPromises()
    check()
    await router.push('/home')
    await flushPromises()
    expect(host.get('.domain-link[aria-pressed=true]').attributes('aria-label')).toBe('工作台')
    await host.findAll('.sheet-name').find(tab=>tab.text()===title)!.trigger('click')
    await flushPromises()
    check()
    const nodes = host.getComponent(WorkspaceSidebar).props('nodes')
    expect(activeTrail(nodes, '/ops-schema', '/hidden')).toEqual([])
    const explicit = { ...nodes[0], key:'schema', path:'/ops-schema' }
    expect(activeTrail([...nodes, explicit], '/ops-schema', '/ops-monitor')).toEqual([explicit])
  } finally {
    host.unmount()
    localStorage.removeItem('luxiu:workspace:' + JSON.stringify(['23','0']))
  }
})

it('loads pinned links on demand, caches only enabled menus and switches navigation layouts',async()=>{
  const pinia=createPinia()
  const session=useSessionStore(pinia)
  session.current={userId:'7',tenant:{id:'9'},permissions:['role.view']} as Identity
  const menu = (name:string,keepAlive:boolean) => ({
    id:name,title:name,code:name,menuType:'ROUTE' as const,routePath:'/'+name,superAdminOnly:false as const,
    visible:true,sortNo:1,keepAlive,affixTab:true,
  })
  session.menus=[menu('home',true),{...menu('group',false),menuType:'GROUP',children:[menu('roles',false)]}]
  const counts:Record<string,number>={}
  const style = document.createElement('style')
  style.textContent = motionCss
  document.head.append(style)
  const routes=['home','roles'].map(path=>({ path,component:defineComponent({
    setup(){counts[path]=(counts[path]??0)+1;return ()=>h('input',{name:path})}
  }) }))
  const router=createRouter({ history:createMemoryHistory(),routes:[{path:'/',component:AdminLayout,children:routes}] })
  vi.mocked(request).mockResolvedValue({})
  await router.push('/roles')
  const host=mount(RouterView,{attachTo:document.body,global:{plugins:[pinia,router],stubs:{
    transition:false, 'transition-group':false,
    WorkspacePreferences:true,PendingBar:true,InboxLink:true,PageFinder:true,
    TenantSwitcher:true,BrandWatermark:true,TDropdown:true,
  }}})
  try {
    const tabs=host.getComponent(WorkspaceTabs)
    expect(tabs.props('tabs').map(tab=>tab.route.path)).toEqual(['/home','/roles'])
    expect(counts).toEqual({roles:1})
    expect(host.get('.workspace').attributes('data-layout')).toBe('split')
    expect(host.get('.domain-link[aria-pressed=true]').attributes('aria-label')).toBe('group')
    expect(host.get('.domain-title').text()).toBe('group')
    expect(host.get('.sidebar-scroll .nav-row').attributes('data-key')).toBe('/roles')
    expect(host.find('.sidebar-scroll [data-key="/home"]').exists()).toBe(false)
    await host.get('.collapse-domain').trigger('click')
    expect(host.find('.sidebar-frame').exists()).toBe(false)
    await host.get('.domain-rail .sidebar-toggle').trigger('click')
    expect(host.get('.domain-title').text()).toBe('group')
    expect(tabs.find('.sheet-x').exists()).toBe(false)
    tabs.vm.$emit('act','maximize',tabs.props('tabs')[0])
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/home')
    expect(tabs.props('maximized')).toBe(true)
    tabs.vm.$emit('act','maximize',tabs.props('tabs')[0])
    await nextTick()
    expect(tabs.props('maximized')).toBe(false)
    const drawer=host.getComponent(WorkspacePreferences)
    const main = host.get('[data-workspace-scroll]').element
    const draft = host.get('input[name="home"]')
    await draft.setValue('draft')
    main.scrollTop = 135
    drawer.vm.$emit('change', { pageTransition: 'fade-up' })
    await router.push('/roles')
    await nextTick()
    const visible = () => host.get('.content > .workspace-page:not([hidden])').element
    expect(visible().querySelector('input[name="roles"]')).toBeTruthy()
    expect(getComputedStyle(visible()).animationName).toBe('page-fade-up')
    expect(main.scrollTop).toBe(0)
    await vi.waitFor(() => expect(host.findAll('.workspace-page')).toHaveLength(1))
    main.scrollTop = 42
    await router.push('/home')
    await nextTick()
    expect(host.get('input[name="home"]').element).toBe(draft.element)
    expect(getComputedStyle(visible()).animationName).toBe('page-fade-up')
    expect((draft.element as HTMLInputElement).value).toBe('draft')
    expect(main.scrollTop).toBe(135)
    expect(counts).toEqual({home:1,roles:2})
    drawer.vm.$emit('change', { pageTransition: 'none' })
    await nextTick()
    await router.push('/roles')
    await flushPromises()
    expect(host.get('.content').attributes('data-page-transition')).toBeUndefined()
    expect(getComputedStyle(visible()).animationName).not.toContain('page-')
    expect(main.scrollTop).toBe(42)
    await router.push('/home')
    await flushPromises()
    drawer.vm.$emit('change',{layoutMode:'top'})
    await nextTick()
    expect(host.find('.top-navigation').exists()).toBe(true)
    expect(host.find('.workspace-sidebar').exists()).toBe(false)
    expect(host.get('.top-navigation').text()).toContain('group')
    drawer.vm.$emit('change',{layoutMode:'classic'})
    await flushPromises()
    expect(host.find('.top-navigation').exists()).toBe(false)
    expect(host.find('.domain-rail').exists()).toBe(false)
    expect(host.find('.sidebar-scroll [data-key="/home"]').exists()).toBe(true)
    expect(host.find('.sidebar-scroll [data-key="group"]').exists()).toBe(true)
    drawer.vm.$emit('change',{layoutMode:'split'})
    await flushPromises()
    await host.get('.domain-link[aria-label="group"]').trigger('click')
    expect(router.currentRoute.value.path).toBe('/home')
    await host.get('.sidebar-scroll [data-key="/roles"]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/roles')
    const visits = counts.roles
    await host.get('.refresh-trigger').trigger('click')
    await flushPromises()
    expect(counts.roles).toBe(visits + 1)
  } finally {
    host.unmount()
    style.remove()
    localStorage.removeItem('luxiu:workspace:' + JSON.stringify(['7','9']))
  }
})

it('keeps numeric route keys out of tab labels without dropping menu titles or business codes', async () => {
  const router = createRouter({ history:createMemoryHistory(), routes:[
    { path:'/dicts/:id/items', component:{}, meta:{ title:'Dictionary items' } },
    { path:'/groups/:code', component:{}, meta:{ title:'Group' } },
  ] })
  await router.push('/dicts/885239092219973/items')
  const route = router.currentRoute.value
  expect(tabLabel(route)).toBe('Dictionary items')
  expect(tabLabel(route, { key:'pay', label:'Payment methods', icon:Palette })).toBe('Payment methods')
  await router.push('/groups/Catalog')
  expect(tabLabel(router.currentRoute.value)).toBe('Group · Catalog')
})

it.each([false,true])('keeps the dark sidebar surface inside the visible panel in light mode (drawer=%s)', async mobile => {
  const root = document.documentElement
  const initial = root.getAttribute('data-mode')
  root.setAttribute('data-mode', 'light')
  const style = document.createElement('style')
  const css = compileStyle({ filename:'workspace.css', source:workspaceCss, id:'dark-sidebar' }).rawResult!.root
  css.walkRules(rule => { if (rule.selector.includes('.dark-sidebar')) style.textContent += rule.toString() })
  document.head.append(style)
  const view = mount(WorkspaceSidebar, {
    attachTo:document.body, global:{ plugins:[createPinia()], stubs:{BrandLogo:true} },
    props:{showing:true, path:'/home', nodes:[], hideAccount:true, rail:false, mobile, dark:true},
  })
  try {
    await flushPromises()
    const outer = document.querySelector<HTMLElement>('.workspace-sidebar.dark-sidebar')!
    const panel = mobile ? outer.querySelector<HTMLElement>('.t-drawer__content-wrapper')! : outer
    const theme = getComputedStyle(outer)
    expect(theme.getPropertyValue('--sub').trim()).toBe('#1e2c42')
    expect(theme.getPropertyValue('--hover').trim()).toBe('#24344d')
    expect(theme.getPropertyValue('--td-bg-color-container').trim()).toBe('#152033')
    expect(style.textContent).toContain('var(--lx-accent) 26%')
    expect(theme.getPropertyValue('--tint')).toContain('26%, #152033')
    expect(getComputedStyle(panel).backgroundColor).toBe('rgb(21, 32, 51)')
    if (mobile) expect(theme.backgroundColor).not.toBe('rgb(21, 32, 51)')
  } finally {
    view.unmount()
    style.remove()
    if (initial == null) root.removeAttribute('data-mode')
    else root.setAttribute('data-mode', initial)
  }
})

it('keeps light content separate from the dark split, collapsed classic flyout and footer', async () => {
  const root = document.documentElement
  const before = root.dataset.mode
  root.dataset.mode = 'light'
  const style = document.createElement('style')
  style.textContent = [
    ':root { --accent:#125cbb; --td-brand-color:#1677ff; --td-text-color-primary:#1d2129; --panel:#fff; --muted:#606671; --ink:#1d2129; --quiet:#616973; --td-comp-size-l:36px; }',
    menuCss,workspaceCss,
  ].join('\n').replaceAll('color-mix(in srgb,var(--lx-accent) 40%,white)', '#a6ccff')
    .replaceAll('color-mix(in srgb, var(--ink) 78%, var(--muted))','var(--text)')
    .replaceAll('color-mix(in srgb, var(--accent) 12%, transparent)','rgba(166,204,255,.12)')
    .replaceAll('color-mix(in srgb, var(--accent) 10%, transparent)','rgba(166,204,255,.1)')
  document.head.append(style)
  const view=mount(WorkspaceSidebar,{attachTo:document.body,props:{
    nodes:navigationItems,path:'/users',mobile:false,rail:false,dark:true,split:true,
  }})
  try {
    await flushPromises()
    const css = (selector:string) => getComputedStyle(document.querySelector(selector)!)
    expect(css('.domain-rail').backgroundColor).toBe('rgb(21, 32, 51)')
    expect(css('.domain-link[aria-pressed=true]').color).toBe('rgb(166, 204, 255)')
    expect(css('.sidebar-frame').backgroundColor).toBe('rgb(21, 32, 51)')
    expect(css('.domain-title').color).toBe('rgb(241, 245, 249)')
    expect(css('.sidebar-foot .nav-row').color).toBe('rgb(203, 213, 225)')
    expect(css('.collapse-domain').color).toBe('rgb(166, 178, 196)')
    await view.setProps({rail:true})
    expect(view.find('.sidebar-frame').exists()).toBe(false)
    expect(css('.domain-rail .sidebar-toggle').color).toBe('rgb(166, 178, 196)')
    const domain = view.get('.domain-link[aria-label="组织"]')
    expect(domain.attributes('aria-haspopup')).toBe('true')
    expect(css('.domain-menu .domain-link[aria-pressed=false]').color).toBe('rgb(166, 178, 196)')
    await view.get('.domain-rail .t-submenu').trigger('mouseenter')
    await vi.waitFor(()=>expect(document.querySelector('.group-fly.t-is-opened [aria-current=page]')).toBeTruthy())
    expect(css('.domain-menu .domain-link[aria-pressed=true] .domain-symbol').color).toBe('rgb(166, 204, 255)')
    expect(css('.group-fly .fly-heading').color).toBe('rgb(183, 196, 213)')
    expect(css('.group-fly [aria-current=page]').color).toBe('rgb(166, 204, 255)')
    await view.setProps({dark:false})
    expect(css('.group-fly [aria-current=page]').color).toBe('rgb(18, 92, 187)')
    document.querySelector<HTMLButtonElement>('.group-fly.t-is-opened [data-key=roles]')!.click()
    await flushPromises()
    expect(view.emitted('navigate')).toEqual([['/roles']])
    expect(view.emitted('toggle')).toBeUndefined()
    await domain.trigger('click')
    expect(view.emitted('toggle')).toHaveLength(1)
    await view.setProps({rail:false})
    await vi.waitFor(()=>expect(document.querySelector('.group-fly.t-is-opened')).toBeNull())
    expect(view.get('.sidebar-scroll [aria-current=page]').attributes('data-key')).toBe('users')
    await view.setProps({split:false,rail:true,dark:true})
    await view.get('.t-submenu').trigger('mouseenter')
    await vi.waitFor(()=>expect(document.querySelector('.group-fly.t-is-opened [aria-current=page]')).toBeTruthy())
    expect(css('.group-fly .fly-heading').color).toBe('rgb(183, 196, 213)')
    expect(css('.group-fly [aria-current=page]').color).toBe('rgb(166, 204, 255)')
    expect(css('.group-fly .fly-heading').whiteSpace).toBe('normal')
    await view.setProps({dark:false})
    expect(css('.group-fly [aria-current=page]').color).toBe('rgb(18, 92, 187)')
    expect(css('.workspace-sidebar').backgroundColor).toBe('rgb(255, 255, 255)')
    await view.setProps({rail:false})
    await vi.waitFor(()=>expect(document.querySelector('.group-fly.t-is-opened')).toBeNull())
    expect(view.get('.sidebar-scroll [aria-current=page]').attributes('data-key')).toBe('users')
  } finally {
    view.unmount()
    style.remove()
    if (before == null) delete root.dataset.mode
    else root.dataset.mode = before
  }
})

it('keeps pin, close, refresh and active text in the same box across CARD, CHROME and PLAIN', async () => {
  const router = createRouter({history:createMemoryHistory(), routes:[{path:'/:page',component:{}}]})
  const tabs:WorkspaceTab[] = []
  for (const path of ['/home','/roles']) {
    await router.push(path)
    tabs.push({route:router.currentRoute.value, serial:tabs.length+1, scroll:0, stale:false, mounting:false,
      state:{guards:new Set(),searches:{},invalidate:vi.fn(),finish:async()=>{}},
    })
  }
  const container = document.createElement('div')
  const style = document.createElement('style')
  style.textContent = ':root{--td-comp-size-m:32px;--accent:#125cbb;--muted:#606671;--panel:#fff;--hover:#f5f9ff;--hair:#eee;--td-brand-color-3:#d0e0ff;}' +
    workspaceCss.replaceAll('color-mix(in srgb, var(--accent) 10%, var(--panel))','#eaf4ff')
      .replaceAll('color-mix(in srgb, var(--accent) 24%, var(--panel))','#c6dcff')
      .replace(/:hover\b/g,'[data-hover]')
  document.head.append(style)
  document.body.append(container)
  const view = mount(WorkspaceTabs,{attachTo:container,props:{tabs,active:tabs[1]}})
  try {
    const css = (selector:string) => getComputedStyle(view.get(selector).element)
    for (const mode of ['CARD','CHROME','PLAIN','CARD']) {
      container.dataset.tabStyle = mode
      for (const selector of ['.sheet.chosen','.sheet-name[aria-current=page]','.sheet-refresh','.sheet.chosen .sheet-x']) {
        expect(css(selector).color).toBe('rgb(18, 92, 187)')
      }
      expect(css('.sheet-pin').color).toBe('rgb(96, 102, 113)')
      expect(css('.sheet.chosen').borderBottomWidth).toBe('1px')
      expect(css('.sheet.chosen').minBlockSize).toBe('32px')
      expect(css('.sheet.chosen').backgroundColor).toBe(mode==='PLAIN' ? 'rgba(0, 0, 0, 0)' : 'rgb(234, 244, 255)')
      const idle=view.get('.sheet:not(.chosen)').element
      idle.setAttribute('data-hover','')
      expect(css('.sheet-pin').color).toBe('rgb(18, 92, 187)')
      idle.removeAttribute('data-hover')
    }
    expect(workspaceCss).toMatch(/\[data-tab-style=PLAIN\] \.sheet\.chosen::after\s*\{[^}]*position: absolute;[^}]*background: currentColor/)
    await view.get('.sheet-refresh').trigger('click')
    await view.get('.sheet.chosen .sheet-x').trigger('click')
    expect(view.emitted('act')?.map(event=>event[0])).toEqual(['refresh','single'])
  } finally { view.unmount(); style.remove(); container.remove() }
})

it.each(['workbench','paged-records','facet-layout'])('centers only the %s page wrapper, preserving the list and nested content', page => {
  const style = document.createElement('style')
  style.textContent = workspaceCss
  const frame = document.createElement('div')
  frame.className = 'workspace'
  frame.innerHTML = `<div class="workspace-main"><main class="content"><div class="workspace-page">
    <section class="${page}"><div class="content"></div></section>
  </div></main></div>`
  document.head.append(style)
  document.body.append(frame)
  try {
    const main = frame.querySelector('main')!
    const size = () => getComputedStyle(main).maxInlineSize
    frame.dataset.width = 'FLUID'
    const fluid = size()
    frame.dataset.width = 'FIXED'
    expect(workspaceCss).toContain('max-inline-size: min(100%, 90rem)')
    expect(size()).toMatch(/^min\(100%, \d+px\)$/)
    expect(getComputedStyle(main).marginInline).toBe('auto')
    expect(getComputedStyle(main.querySelector('.content')!).maxInlineSize).toBe(fluid)
    frame.classList.add('is-maximized')
    expect(size()).toBe(fluid)
    frame.classList.remove('is-maximized')
    frame.dataset.width = 'FLUID'
    expect(size()).toBe(fluid)
  } finally { frame.remove(); style.remove() }
})

it('keeps the desktop split tracks, dark rail, and selected pill bound to the current palette', () => {
  expect(workspaceCss).toContain('--domain-width: 68px')
  expect(workspaceCss).toContain('--side: calc(var(--domain-width) + 184px)')
  expect(workspaceCss).toContain('grid-template-columns: var(--domain-width) minmax(0,1fr)')
  expect(workspaceCss).toMatch(/\.domain-rail\s*\{[^}]*--rail-bg: #f8fafc;[^}]*color: var\(--muted\);[^}]*border-inline-end: 1px solid var\(--hair\)/)
  expect(workspaceCss).toMatch(/:is\(\[data-mode=dark\], \.dark-sidebar\) \.domain-rail\s*\{[^}]*--rail-bg: var\(--td-bg-color-container\)/)
  expect(workspaceCss).toMatch(/\.domain-link\.t-button\[aria-pressed=true\] \{[^}]*var\(--accent\) 12%, transparent\);[^}]*color: var\(--accent\); font-weight: 600;/)
  expect(workspaceCss).toMatch(/\[data-tab-style=CARD\] \.sheet \{[^}]*border-radius: 999px; background: var\(--panel\)/)
  expect(workspaceCss).toMatch(/\[data-tab-style=CARD\] \.sheet\.chosen \{[^}]*var\(--accent\) 10%, var\(--panel\)[^}]*border-color: color-mix\(in srgb, var\(--accent\) 24%, var\(--panel\)/)
  expect(workspaceCss).toContain('.sheet.chosen { font-weight: 600; color: var(--accent); }')
  expect(workspaceCss).not.toMatch(/(?:\.sheet\.chosen|\.domain-rail)\s*\{[^}]*var\(--lx-accent-ink\)/)
})
