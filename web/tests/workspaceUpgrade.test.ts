import { afterEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { createRouter, createMemoryHistory, RouterView } from 'vue-router'
import { flushPromises, mount } from '@vue/test-utils'
import { defineComponent, h, nextTick } from 'vue'
import { useSessionStore, type Identity } from '../src/modules/identity/stores/sessionStore'
import { ApiError, request } from '../src/utils/apiClient'
import { t } from '../src/modules/localization/messages'
import { provideActivity } from '../src/modules/collaboration/activity'
import AdminLayout from '../src/layout/AdminLayout.vue'
import WorkspaceTabs from '../src/layout/WorkspaceTabs.vue'
import WorkspacePreferences from '../src/layout/WorkspacePreferences.vue'
import { ElButton, ElSegmented, ElSwitch } from 'element-plus'
import { Palette } from '../src/modules/menu/offlineIcons'
import { readLoginAppearance } from '../src/appearance/preferences'
import ScreenLock from '../src/layout/ScreenLock.vue'
import MenuBadge from '../src/layout/MenuBadge.vue'
import { contextMenu } from '../src/layout/contextMenu'

vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request: vi.fn(),
}))
afterEach(() => vi.restoreAllMocks())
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
    expect(view.get('[role=alert]').text()).toBe(t('error.LOCAL_PASSWORD_UNAVAILABLE'))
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
    id:String(i),title:routePath,code:routePath,scope:'COMMON',visible:true,menuType:'ROUTE',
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

it('edits each workspace choice from the drawer and restores defaults',async()=>{
  const view = mount(WorkspacePreferences,{props:{modelValue:true,preferences:{
    layoutMode:'SIDE',tabStyle:'CARD',darkSidebar:false,contentWidth:'FLUID',tableDensity:'DEFAULT',sidebarCollapsed:false,tableStripe:false,
    motionEnabled:true, pageTransition:'fade-slide', dialogTransition:'native', themeTransition:'circle',
  }},attachTo:document.body})
  await flushPromises()
  try {
    const values=['MIX','CHROME','FIXED','RELAXED']
    const groups=view.findAllComponents(ElSegmented)
    expect(groups).toHaveLength(4)
    groups.forEach((group,index)=>group.vm.$emit('change',values[index]))
    const switches = view.findAllComponents(ElSwitch)
    expect(switches).toHaveLength(3)
    switches.forEach(control => control.vm.$emit('change',!control.props('modelValue')))
    expect(view.emitted('change')).toEqual([[{layoutMode:'MIX'}],[{tabStyle:'CHROME'}],[{contentWidth:'FIXED'}],[{tableDensity:'RELAXED'}],[{darkSidebar:true}],[{tableStripe:true}],[{motionEnabled:false}]])
    document.querySelector<HTMLButtonElement>('.el-drawer__footer button')!.click()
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
    TenantSwitcher:true, BrandWatermark:true, ElDropdown:true,
  }}})
  try {
    await flushPromises()
    const trigger = host.findAllComponents(ElButton).find(button => button.classes('preference-trigger'))!
    expect(trigger.props('icon')).toBe(Palette)
    const toggle = host.get('.workspace-tools .mode-trigger')
    expect(toggle.attributes('aria-label')).toBe(t('appearance.dark'))
    await toggle.trigger('click')
    expect(trigger.attributes('aria-expanded')).toBe('false')
    expect(document.documentElement.dataset.mode).toBe('dark')
    expect(readLoginAppearance().mode).toBe('dark')
    await trigger.trigger('click')
    await flushPromises()
    const modes = document.querySelectorAll<HTMLButtonElement>('.el-drawer .theme-inline .mode-options button')
    expect(modes[1].getAttribute('aria-pressed')).toBe('true')
    modes[0].click()
    await nextTick()
    expect(toggle.attributes('aria-pressed')).toBe('false')
    expect(document.documentElement.dataset.mode).toBe('light')
    expect(readLoginAppearance().mode).toBe('light')
    expect(request).not.toHaveBeenCalled()
  } finally { host.unmount() }
})

it('loads pinned links on demand, caches only enabled menus and switches navigation layouts',async()=>{
  const pinia=createPinia()
  const session=useSessionStore(pinia)
  session.current={userId:'7',tenant:{id:'9'},permissions:['role.view']} as Identity
  const menu = (name:string,keepAlive:boolean) => ({
    id:name,title:name,code:name,menuType:'ROUTE' as const,routePath:'/'+name,scope:'COMMON' as const,
    visible:true,sortNo:1,keepAlive,affixTab:true,
  })
  session.menus=[menu('home',true),{...menu('group',false),menuType:'GROUP',children:[menu('roles',false)]}]
  const counts:Record<string,number>={}
  const routes=['home','roles'].map(path=>({ path,component:defineComponent({
    setup(){counts[path]=(counts[path]??0)+1;return ()=>h('input',{name:path})}
  }) }))
  const router=createRouter({ history:createMemoryHistory(),routes:[{path:'/',component:AdminLayout,children:routes}] })
  vi.mocked(request).mockResolvedValue({})
  await router.push('/roles')
  const host=mount(RouterView,{attachTo:document.body,global:{plugins:[pinia,router],stubs:{
    transition:false, 'transition-group':false,
    WorkspaceSidebar:true,WorkspacePreferences:true,PendingBar:true,InboxLink:true,PageFinder:true,
    TenantSwitcher:true,BrandWatermark:true,ElDropdown:true,
  }}})
  try {
    const tabs=host.getComponent(WorkspaceTabs)
    expect(tabs.props('tabs').map(tab=>tab.route.path)).toEqual(['/home','/roles'])
    expect(counts).toEqual({roles:1})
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
    expect(host.find('.fade-up-enter-active input[name="roles"]').exists()).toBe(true)
    expect(main.scrollTop).toBe(0)
    await vi.waitFor(() => expect(host.findAll('.workspace-page')).toHaveLength(1))
    main.scrollTop = 42
    await router.push('/home')
    await nextTick()
    expect(host.get('input[name="home"]').element).toBe(draft.element)
    expect((draft.element as HTMLInputElement).value).toBe('draft')
    expect(main.scrollTop).toBe(135)
    expect(counts).toEqual({home:1,roles:2})
    drawer.vm.$emit('change', { pageTransition: 'none' })
    await nextTick()
    await router.push('/roles')
    await flushPromises()
    expect(host.find('[class*="-enter-active"] input[name="roles"]').exists()).toBe(false)
    expect(main.scrollTop).toBe(42)
    await router.push('/home')
    await flushPromises()
    drawer.vm.$emit('change',{layoutMode:'TOP'})
    await nextTick()
    expect(host.find('.top-navigation').exists()).toBe(true)
    expect(host.find('workspace-sidebar-stub').exists()).toBe(false)
    drawer.vm.$emit('change',{layoutMode:'MIX'})
    await flushPromises()
    await host.findAll('.top-navigation .el-menu-item')[1].trigger('click')
    await flushPromises()
    expect(host.getComponent({name:'WorkspaceSidebar'}).props('nodes')[0].path).toBe('/roles')
  } finally {
    host.unmount()
    localStorage.removeItem('luxiu:workspace:' + JSON.stringify(['7','9']))
  }
})
