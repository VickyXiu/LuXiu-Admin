import { expect, it } from 'vitest'
import { createApp, effectScope, reactive } from 'vue'
import { routeLocationKey } from 'vue-router'
import { mount } from '@vue/test-utils'
import { ViewModuleIcon as Grid } from 'tdesign-icons-vue-next'
import WorkspaceSidebar from '../src/layout/WorkspaceSidebar.vue'
import { createPinia, setActivePinia } from 'pinia'
import { useWorkspaceOptions } from '../src/layout/useWorkspaceOptions'
import { useTableTools } from '../src/hooks/useTableTools'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'

it('isolates columns by route even for a shared endpoint and keeps them on reload, not after reset', () => {
  const pinia = createPinia()
  const routerPage = reactive({ path:'/security', fullPath:'/security?page=1' })
  const app = createApp({}).use(pinia).provide(routeLocationKey, routerPage as any)
  useSessionStore(pinia).current = { userId:'4', tenant:{id:'20'} } as Identity
  const scope = effectScope()
  const read = (api = '/audit/logs') => scope.run(() => app.runWithContext(
    () => useTableTools(api, { name:'common.name', status:'common.status', code:'common.code' })))!
  try {
    const a = read()
    a.move('code', -1)
    a.toggle('name', false)
    routerPage.fullPath = '/security?page=2'
    expect(read().visibleIds).toEqual(['code','status'])
    expect(read('/other').visibleIds).toEqual(['name','status','code'])
    routerPage.path = '/audit-logs'
    expect(a.visibleIds).toEqual(['name','status','code'])
    a.toggle('code', false)
    routerPage.path = '/security'
    expect(a.visibleIds).toEqual(['code','status'])
    a.reset()
    expect(read().visibleIds).toEqual(['name','status','code'])
    routerPage.path = '/audit-logs'
    expect(read().visibleIds).toEqual(['name','status'])
  } finally {
    scope.stop()
    localStorage.clear()
  }
})

it('restores rail, order and visibility only for the same account, tenant and table', () => {
  setActivePinia(createPinia())
  const scope = effectScope()
  const session = useSessionStore()
  const who = (userId:string, id:string) => { session.current = {userId,tenant:{id}} as Identity }
  const columns = {code:'common.code',name:'common.name',status:'common.status'}
  const tools = scope.run(() => useTableTools('/roles',columns))!
  const workspace = useWorkspaceOptions()
  who('1','23')
  workspace.update({sidebarCollapsed:true})
  tools.move('name',-1)
  tools.toggle('status', false)
  expect(tools.visibleIds).toEqual(['name','code'])
  expect(scope.run(() => useTableTools('/users',columns))!.visibleIds).toEqual(Object.keys(columns))
  who('1','24')
  expect(workspace.preferences.sidebarCollapsed).toBe(false)
  expect(tools.visibleIds).toEqual(Object.keys(columns))
  tools.toggle('name',false)
  who('12','3')
  expect(tools.visibleIds).toEqual(Object.keys(columns))
  who('2','23')
  expect(workspace.preferences.sidebarCollapsed).toBe(false)
  expect(tools.visibleIds).toEqual(Object.keys(columns))
  who('1','23')
  expect(workspace.preferences.sidebarCollapsed).toBe(true)
  expect(JSON.parse(localStorage.getItem('luxiu:workspace:["1","23"]')!).sidebarCollapsed).toBe(true)
  expect(tools.visibleIds).toEqual(['name','code'])
  tools.reset()
  workspace.update({sidebarCollapsed:false})
  who('1','24')
  expect(tools.visibleIds).toEqual(['code','status'])
  who('','')
  expect(tools.visibleIds).toEqual(Object.keys(columns))
  scope.stop()
  workspace.$dispose()
  localStorage.clear()
})

it.each([
  ['/home', []],
  ['/users', ['accounts']],
])('initializes expanded groups from %s and restores the local sidebar state of the active tenant', (path, expected) => {
  setActivePinia(createPinia())
  const key = 'luxiu:workspace:["1","23"]'
  const other = 'luxiu:workspace:["1","24"]'
  localStorage.setItem(other, JSON.stringify({sidebarCollapsed:true}))
  const session = useSessionStore()
  session.current = {userId:'1',tenant:{id:'23'}} as Identity
  const workspace = useWorkspaceOptions()
  const nodes = [
    {key:'home',label:'Home',icon:Grid,path:'/home'},
    {key:'accounts',label:'Accounts',icon:Grid,children:[{key:'users',label:'Users',icon:Grid,path:'/users'}]},
    {key:'settings',label:'Settings',icon:Grid,children:[{key:'texts',label:'Texts',icon:Grid,path:'/lang-texts'}]},
  ]
  const view = mount(WorkspaceSidebar, {props:{nodes,path,rail:workspace.preferences.sidebarCollapsed,mobile:false}})
  expect(view.findAll('[aria-expanded=true]').map(row => row.attributes('data-key'))).toEqual(expected)
  expect(localStorage.getItem(key)).toBeNull()
  session.current = {userId:'1',tenant:{id:'24'}} as Identity
  expect(workspace.preferences.sidebarCollapsed).toBe(true)
  expect(JSON.parse(localStorage.getItem(other)!)).toEqual({sidebarCollapsed:true})
  view.unmount()
  workspace.$dispose()
  localStorage.clear()
})
