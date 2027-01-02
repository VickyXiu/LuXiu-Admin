import { flushPromises, mount } from '@vue/test-utils'
import { FileIcon as Document, ViewModuleIcon as Grid } from 'tdesign-icons-vue-next'
import { computed, defineComponent, h, nextTick, ref, shallowRef } from 'vue'
import { createPinia } from 'pinia'
import { afterEach, expect, it, vi } from 'vitest'
import WorkspaceSidebar from '../src/layout/WorkspaceSidebar.vue'
import TopMenuItems from '../src/layout/TopMenuItems.vue'
import PageFinder from '../src/layout/PageFinder.vue'
import { currentItem, destinations, type MenuNode } from '../src/layout/navigation'
import { contextMenu, fallbackMenu } from '../src/layout/contextMenu'
import { useSessionStore, type Identity, type Menu } from '../src/modules/tenancy/composables/sessionStore'
import { useRecentPages } from '../src/layout/useRecentPages'
import { menuIcon } from '../src/components/icons/iconRegistry'
import { externalTarget } from '../src/modules/configuration/model/targets'

function entry(id:string, title:string, menuType:Menu['menuType'], fields:Partial<Menu>):Menu {
  return { id, code:title, title, menuType, sortNo:5, visible:true, superAdminOnly:false, ...fields }
}
const frame = entry('2','manual','EXTERNAL',{ url:'https://help.example.org/manual', openMode:'EMBED' })
const link = entry('3','docs','EXTERNAL',{ url:'https://help.example.org/docs', openMode:'NEW_WINDOW' })
const report = entry('4','stats','REPORT',{ reportId:'9007199254740995' })
const route = entry('1','catalog','ROUTE',{ routePath:'/users', permissionCode:'user.view', sortNo:1 })
const group = entry('5','group','GROUP',{ children:[frame,link,route,report] })

afterEach(() => { vi.restoreAllMocks() })

it('Ctrl+K 按最近访问顺序展示最多六项，支持上下循环、回车跳转和单独清空', async () => {
  const pinia = createPinia()
  const session = useSessionStore(pinia)
  const enter = (userId: string, id: string) => { session.current = { userId, tenant:{id} } as Identity }
  enter('a','1')
  const path = ref('/home')
  const menu = shallowRef<MenuNode[]>(['home','users','orgs','roles','menus','positions','notices','reports'].map(key =>
    ({key, label:key, icon:Grid, path:'/'+key})))
  menu.value = [...menu.value, { key:'help', label:'Help', icon:Document, frameUrl:'https://help.example.org', path:'/external/1' }]
  const navigate = vi.fn()
  const Host = defineComponent({
    setup() {
      const { recent, clearRecent } = useRecentPages(computed(() => destinations(menu.value)), path)
      return () => h(PageFinder, { menu:menu.value, recent:recent.value, onNavigate:navigate, onClearRecent:clearRecent })
    },
  })
  const view = mount(Host,{ global:{ plugins:[pinia], stubs:{
    PageDialog: { props:['modelValue'], template:'<div v-if="modelValue"><slot/></div>' },
  } } })
  const open = async () => {
    window.dispatchEvent(new KeyboardEvent('keydown',{key:'k',ctrlKey:true}))
    await nextTick()
  }
  const rows = () => view.findAll('[role=option]').map(row => row.text())
  try {
    for (const page of [...menu.value.map(item => item.path!), '/users', '/roles', '/home', '/login']) {
      path.value = page
      await nextTick()
    }
    await open()
    expect(rows()).toEqual(['roles','users','reports','notices','positions','menus'])
    const input = view.get('input')
    await input.trigger('keydown.up')
    expect(view.get('[aria-selected=true]').text()).toBe('menus')
    await input.trigger('keydown.down')
    await input.trigger('keydown.down')
    await input.trigger('keydown.enter')
    expect(navigate).toHaveBeenCalledWith('/users')
    await open()
    enter('a','2')
    await nextTick()
    expect(rows()).toEqual([])
    path.value = '/orgs'
    await nextTick()
    path.value = '/home'
    await nextTick()
    enter('b','2')
    await nextTick()
    expect(rows()).toEqual([])
    enter('a','1')
    await nextTick()
    menu.value = menu.value.filter(item => item.key !== 'roles').map(item => item.key === 'users' ? {...item,label:'Members'} : item)
    await nextTick()
    expect(rows()).toEqual(['Members','reports','notices','positions','menus'])
    await view.get('.recent-heading button').trigger('click')
    expect(rows()).toEqual([])
    expect(localStorage.getItem('luxiu:recent-pages:["a","1"]')).toBeNull()
    enter('a','2')
    await nextTick()
    expect(rows()).toEqual(['orgs'])
    await view.get('input').setValue('Members')
    expect(rows()).toEqual(['Members'])
    expect(localStorage.getItem('luxiu:recent-pages:["a","2"]')).toBe('["/orgs"]')
  } finally {
    view.unmount()
    localStorage.clear()
  }
})

it.each([
  [true,'tenants'], [false,'roles'], [false,'notices'],
] as const)('%s/%s 仅在侧栏与搜索注册列表入口', (superAdminOnly,resource) => {
  const list = '/' + resource
  const path = list + '/new'
  const platform = superAdminOnly
  const runtime = contextMenu([
    entry('1',resource,'ROUTE',{superAdminOnly,routePath:list}),
    entry('2','create','ROUTE',{superAdminOnly,routePath:path}),
  ],platform,() => true)
  for (const tree of [fallbackMenu(platform,() => true),runtime]) {
    const leaves = destinations(tree)
    expect(leaves.some(item => item.path === path)).toBe(false)
    expect(leaves.filter(item => currentItem(item,list)).map(item => item.path)).toEqual([list])
  }
})

it('外链接受 HTTPS 和两个指定 HTTP 回环主机，拒绝其他主机、主机缩写、登录信息和非网页协议', () => {
  for (const url of ['https://help.example.org/path', 'http://127.0.0.1', 'http://localhost/',
    'HTTP://LOCALHOST:8080/a?q=1#next', 'http://127.0.0.1:65535/a']) {
    expect(externalTarget(url)).toBe(url)
  }
  for (const url of ['http://example.org', 'http://127.0.0.1.example.org', 'http://localhost.example.org',
    'http://localhost@internal.example.org', 'http://127.1', 'http://127.0.0.2', 'http://[::1]', 'http://localhost:65536',
    'https://user@host', 'https://@example.org', 'javascript:void(0)', 'data:text/plain,abc', '//example.org', 'https:///path']) {
    expect(externalTarget(url), url).toBeUndefined()
  }
})

it('四种类型按服务端顺序和名称渲染，搜索与树菜单复用同一目标，新窗口不创建业务页签', async () => {
  const nodes = contextMenu([group], false, () => true)
  const leaves = destinations(nodes)
  expect(leaves.map(item => item.key)).toEqual(['/users', '/external/2', '/external/3', '/reports?reportId=9007199254740995'])
  expect(leaves.at(-1)?.path).toBe('/reports?reportId=9007199254740995')
  expect(menuIcon('Grid')).toBe(Grid)
  expect(menuIcon('__proto__')).toBe(Document)
  const navigate = vi.fn()
  const open = vi.spyOn(window, 'open').mockReturnValue(null)
  const view = mount(WorkspaceSidebar, { props: {
    nodes, rail: false, mobile: false, path: '/external/2', onNavigate: navigate,
  } })
  expect(view.get('[aria-current="page"]').text()).toBe('manual')
  expect(currentItem({ ...leaves[0], path: '/reports' }, leaves[3].path!)).toBe(false)
  for (const item of leaves) await view.get('[data-key="' + item.key + '"]').trigger('click')
  expect(navigate.mock.calls.flat()).toEqual(['/users', '/external/2', leaves[3].path])
  expect(open).toHaveBeenCalledWith(link.url, '_blank', 'noopener,noreferrer')
  view.unmount()

  const finder = mount(PageFinder, { props: { menu: nodes }, global: { stubs: {
    PageDialog: { props:['modelValue'], template:'<div v-if="modelValue"><slot/></div>' },
  } } })
  window.dispatchEvent(new KeyboardEvent('keydown', { key: 'k', ctrlKey: true }))
  await nextTick()
  await finder.get('input').setValue('stats')
  expect(finder.findAll('.search-results button')).toHaveLength(1)
  await finder.get('input').trigger('keydown.enter')
  expect(finder.emitted('navigate')).toEqual([[leaves[3].path]])
  finder.unmount()
})

it('递归过滤无权限、跨域和无效菜单目标', () => {
  const invalid = entry('6','bad','GROUP',{ children:[
    report, route, entry('7','wrong','ROUTE',{routePath:'/missing'}),
    entry('8','nested','ROUTE',{routePath:'/external/2'}),
    {...frame,url:'http://example.org'}, {...link,url:'data:text/plain,x'},
  ] })
  expect(contextMenu([invalid],false,code => !code)).toEqual([])
  expect(contextMenu([group],true,() => true)).toHaveLength(1)
  expect(contextMenu([{...group,superAdminOnly:true}],false,() => true)).toEqual([])
})

function sidebar(path: string, delayed = false) {
  const leaf = (key:string) => ({key,label:key,icon:Document,path:'/'+key})
  const folder = (key:string, children:MenuNode[]) => ({key,label:key,icon:Grid,children})
  const nodes = [leaf('home'), folder('operations',[leaf('tenants')]), folder('system',[
    folder('accounts',[leaf('users')]), folder('language',[folder('translation',[leaf('lang-texts')])]),
  ])]
  const view = mount(WorkspaceSidebar, { props:{nodes:delayed ? [] : nodes,path,rail:false,mobile:false}, attachTo:document.body })
  const row = (key:string) => view.get<HTMLButtonElement>('[data-key="'+key+'"]')
  const open = () => view.findAll('[aria-expanded=true]').map(button => button.attributes('data-key'))
  return {view,nodes,row,open}
}

it('双栏收起仍支持切换一级域，手机沿用抽屉完整目录并随选中路由展开', async () => {
  const { view, nodes } = sidebar('/users')
  try {
    await view.setProps({ split:true, rail:true })
    expect(view.find('.sidebar-frame').exists()).toBe(false)
    expect(view.get('.domain-link[aria-pressed=true]').attributes('aria-label')).toBe('system')
    await view.get('.domain-link[aria-label="operations"]').trigger('click')
    expect(view.emitted('toggle')).toEqual([[]])
    await view.setProps({ rail:false })
    expect(view.get('.domain-title').text()).toBe('operations')
    expect(view.get('.sidebar-scroll .nav-row').attributes('data-key')).toBe('tenants')
    await view.setProps({ rail:true, mobile:true })
    await view.setProps({ showing:true })
    await flushPromises()
    const drawer = document.querySelector('.workspace-sidebar.t-drawer')!
    expect(drawer.querySelector('.domain-rail')).toBeNull()
    expect(drawer.querySelector('.sidebar-scroll [aria-current=page]')?.getAttribute('data-key')).toBe('users')
    for (const node of nodes) expect(drawer.querySelector('[data-key="'+node.key+'"]')).not.toBeNull()
    await view.setProps({ mobile:false, showing:false, rail:false })
    expect(view.get('.domain-title').text()).toBe('system')
    await view.get('.domain-home').trigger('click')
    expect(view.emitted('navigate')).toEqual([['/home']])
  } finally { view.unmount() }
})

it('互斥展开根目录和子目录，折叠后重新打开不会恢复旧子目录', async () => {
  const {view,row,open} = sidebar('/home')
  await row('operations').trigger('click')
  expect(open()).toEqual(['operations'])
  await row('system').trigger('click')
  expect(open()).toEqual(['system'])
  await row('system').trigger('click')
  expect(open()).toEqual([])
  await row('system').trigger('click')
  await row('language').trigger('click')
  await row('translation').trigger('click')
  expect(open()).toEqual(['system','language','translation'])
  await row('accounts').trigger('click')
  expect(open()).toEqual(['system','accounts'])
  await row('language').trigger('click')
  expect(open()).toEqual(['system','language'])
  await row('language').trigger('click')
  expect(open()).toEqual(['system'])
  await row('accounts').trigger('click')
  await row('operations').trigger('click')
  await row('system').trigger('click')
  expect(open()).toEqual(['system'])
  view.unmount()
})

it('菜单异步到达与页签往返只展开活动页祖先，顶层和未知页面关闭所有目录', async () => {
  const {view,nodes,row,open} = sidebar('/users', true)
  expect(open()).toEqual([])
  await view.setProps({nodes})
  expect(open()).toEqual(['system','accounts'])
  await row('language').trigger('click')
  for (const [path, branch] of [
    ['/tenants',['operations']], ['/lang-texts',['system','language','translation']],
    ['/users',['system','accounts']], ['/home',[]], ['/tenants',['operations']],
    ['/account',[]], ['/users',['system','accounts']], ['/unknown',[]],
  ] as const) {
    await view.setProps({path})
    expect(open(), path).toEqual(branch)
  }
  view.unmount()
})

it('方向键遵循相同的单分支规则并可返回父目录', async () => {
  const {view,row,open} = sidebar('/tenants')
  await row('system').trigger('keydown',{key:'ArrowRight'})
  expect(open()).toEqual(['system'])
  await row('system').trigger('keydown',{key:'ArrowRight'})
  expect(document.activeElement).toBe(row('accounts').element)
  await row('accounts').trigger('keydown',{key:'ArrowRight'})
  await row('language').trigger('keydown',{key:'ArrowRight'})
  expect(open()).toEqual(['system','language'])
  await row('language').trigger('keydown',{key:'ArrowLeft'})
  expect(open()).toEqual(['system'])
  await row('language').trigger('keydown',{key:'ArrowLeft'})
  expect(document.activeElement).toBe(row('system').element)
  await row('system').trigger('keydown',{key:'Escape'})
  expect(open()).toEqual([])
  view.unmount()
})

it('hides retired personal notices even with legacy menu seeds',()=>{
  const old = [entry('10','t.notice.mine','ROUTE',{ routePath:'/home' }),entry('11','older','ROUTE',{routePath:'/notices/mine'})]
  expect(contextMenu(old,false,()=>true)).toEqual([])
  expect(fallbackMenu(false,()=>true).some(node=>node.path==='/notices/mine')).toBe(false)
})

it('顶部通栏使用真实可见路径激活深层页，点击菜单仍发出对应路由', async () => {
  const nodes = [
    { key:'/home', path:'/home', label:'工作台', icon:Grid },
    { key:'settings', label:'配置', icon:Grid, children:[
      { key:'/dicts', path:'/dicts', label:'数据字典', icon:Document },
    ] },
  ]
  const view = mount(TopMenuItems, { props:{ nodes, path:'/dicts/100/items' }, attachTo:document.body })
  try {
    expect(view.getComponent({name:'THeadMenu'}).props('value')).toBe('/dicts')
    expect(view.getComponent({name:'THeadMenu'}).props('expandType')).toBe('popup')
    await view.get('.t-menu__item').trigger('click')
    expect(view.emitted('choose')).toEqual([[nodes[0]]])
    await view.setProps({path:'/home'})
    expect(view.getComponent({name:'THeadMenu'}).props('value')).toBe('/home')
  } finally { view.unmount() }
})
