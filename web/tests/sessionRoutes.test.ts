import { queryClient, queryScope } from '../src/utils/queryClient'
import { mockTransport } from './mockTransport'
import { createPinia } from 'pinia'
import { computed } from 'vue'
import { createMemoryHistory, matchedRouteKey, type Router } from 'vue-router'
import { flushPromises, shallowMount } from '@vue/test-utils'
import * as dialogs from '../src/components/confirmAction'
import { Dropdown as TDropdown } from 'tdesign-vue-next'
import { beforeEach, afterEach, expect, it, vi } from 'vitest'
import { createRoutes } from '../src/router'
import { useSessionStore } from '../src/modules/tenancy/composables/sessionStore'
import { loadApiConfiguration, request, setAccessToken, hasAccessToken } from '../src/utils/apiClient'
import { activeLanguages } from '../src/modules/configuration/composables/activeLanguagesStore'
import { localeState, t } from '../src/modules/configuration/composables/messageStore'
import AdminLayout from '../src/layout/AdminLayout.vue'

const config = 'API_BASE_URL=/api\nPAGE_DEFAULT_SIZE=20\nPAGE_MAX_SIZE=100\nPAGE_SIZE_OPTIONS=20,100\nTENANT_SEARCH_SIZE=10\nWORKBENCH_RECENT_SIZE=5'
const http = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>()
const result = (data: unknown) => Response.json({ code: 'OK', data, traceId: 'sample' })
const current = (id: string, limited = false) => ({
  watermarkConfig: {enabled:true,gapX:140,gapY:100,fontSize:17,opacity:12},
  tenantId: id, originTenantId: id, userId: '9007199254740993', account: 'Demo', tenant: { id }, isSuperAdmin: id === '0', actingTenant: null,
  permissions: ['system.tenants.view','role.view'], canSwitchTenant: true, mustChangePassword: limited,
})
beforeEach(async () => {
  http.mockReset()
  vi.stubGlobal('fetch', mockTransport((url:string, init?:RequestInit) => {
    if (url.startsWith('/api/v1/languages/active')) return Promise.resolve(result([]))
    if (url === '/api/v1/account/language' && init?.method !== 'PUT') return Promise.resolve(result({code:null}))
    return http(url,init)
  }))
  http.mockResolvedValueOnce(new Response(config)).mockResolvedValueOnce(new Response(''))
  await loadApiConfiguration()
  localeState.code = 'en-US'
})
afterEach(() => { setAccessToken(''); vi.unstubAllGlobals() })
it('registers only the unified entries and preserves the return address on anonymous requests', async () => {
  const router = createRoutes(createPinia(), createMemoryHistory())
  expect(router.getRoutes().map(row => row.path).filter(path => /^\/[pt]\//.test(path))).toEqual([])
  await router.push('/users?keyword=abc')
  expect(router.currentRoute.value.path).toBe('/login')
  expect(router.currentRoute.value.query.next).toBe('/users?keyword=abc')
})
it('prevents a second sign-out and cancels late 401s before they can replay an old page request', async () => {
  const pinia = createPinia()
  const session = useSessionStore(pinia)
  const router = createRoutes(pinia, createMemoryHistory())
  setAccessToken('first', 'renew')
  http.mockResolvedValueOnce(result(current('0'))).mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({}))
  await router.push('/login')
  expect(router.currentRoute.value.path).toBe('/home')
  let readResponse!: (response: Response) => void
  let logoutResponse!: (response: Response) => void
  http.mockImplementationOnce(() => new Promise(resolve => { readResponse = resolve }))
    .mockImplementationOnce(() => new Promise(resolve => { logoutResponse = resolve }))
  const read = request('/tenants')
  await flushPromises()
  const leaving = session.logout()
  expect(await session.logout()).toBe(false)
  readResponse(Response.json({ code:'AUTH_REQUIRED' }, { status:401 }))
  await expect(read).rejects.toMatchObject({ name:'AbortError' })
  logoutResponse(result(true))
  await leaving
  expect(http.mock.calls.slice(5).map(([url]) => url)).toEqual(['/api/v1/tenants','/api/v1/auth/logout'])
  expect(session.current).toBeNull()
  expect(hasAccessToken()).toBe(false)
})
// Shallow mounted layouts still need the parent RouterView record for navigation guards.
const layoutRoute = (router: Router) => ({ [matchedRouteKey]: computed(() => router.currentRoute.value.matched[0]) })
it('keeps the menu trail above the tab strip, omitting both during mandatory password change', async () => {
  const pinia = createPinia()
  const router = createRoutes(pinia, createMemoryHistory())
  const session = useSessionStore(pinia)
  setAccessToken('first')
  const node = {visible:true,superAdminOnly:true,sortNo:1,menuType:'GROUP'}
  const menus = [{...node,id:'7',title:'Operations',children:[{...node,id:'8',title:'Clients',
    children:[{...node,id:'9',title:'Tenants',menuType:'ROUTE',routePath:'/tenants'}]}]}]
  http.mockResolvedValueOnce(result(current('0'))).mockResolvedValueOnce(result(menus)).mockResolvedValueOnce(result({}))
  await router.push('/tenants')
  vi.stubGlobal('matchMedia', () => ({ matches:true, addEventListener() {}, removeEventListener() {} }))
  const warnHandler=vi.fn()
  const view = shallowMount(AdminLayout, {global:{plugins:[pinia,router],provide:layoutRoute(router),config:{warnHandler}}})
  try {
    const bar = view.getComponent({name:'WorkspaceTabs'})
    expect(bar.props('tabs').map((tab:{route:{path:string}}) => tab.route.path)).toEqual(['/home','/tenants'])
    expect(bar.props('tabs')[0].dormant).toBe(true)
    expect(view.find('.open-navigation').exists()).toBe(true)
    expect(warnHandler).not.toHaveBeenCalled()
    expect(view.findAll('.workspace-header .crumb span').map(el=>el.text())).toEqual(['Operations','Clients','Tenants'])
    expect(view.find('.workspace > .workspace-main .workspace-top > workspace-tabs-stub').exists()).toBe(true)
    expect(router.resolve('/tenants/42/feature-grants').name).toBe('missing')
    await router.push('/account')
    expect(view.findAll('.crumb span').map(el=>el.text())).toEqual([t('common.account')])
    session.current = {...session.current!,mustChangePassword:true}
    await flushPromises()
    expect(view.find('.workspace-breadcrumb, workspace-tabs-stub').exists()).toBe(false)
  } finally { view.unmount() }
})

it('keeps the signed-in identity on the watermark across profile and tenant changes', async () => {
  const pinia = createPinia()
  const router = createRoutes(pinia, createMemoryHistory())
  const session = useSessionStore(pinia)
  setAccessToken('first')
  http.mockResolvedValueOnce(result(current('0'))).mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({}))
  await router.push('/home')
  vi.stubGlobal('matchMedia', () => ({ matches:false, addEventListener() {}, removeEventListener() {} }))
  const view = shallowMount(AdminLayout, { global:{ plugins:[pinia, router], provide:layoutRoute(router), stubs:{ BrandWatermark:false } } })
  try {
    const main = view.get('#workspace-content').element
    expect(view.getComponent({name:'TWatermark'}).props('watermarkContent')).toMatchObject([{text:'Demo'}])
    const layer = view.getComponent({name:'TWatermark'})
    expect(layer.props()).toMatchObject({x:140,y:100,alpha:0.12})
    expect(layer.props('watermarkContent')).toMatchObject([{fontSize:17,fontColor:expect.stringContaining('rgb')}])
    expect(layer.attributes('style')).toContain('position: fixed')
    let enabled = false
    http.mockImplementation(async url => result(url === '/api/v1/auth/me' ? { ...current('0'), watermarkConfig:{ ...current('0').watermarkConfig, enabled } } : {}))
    await session.refreshDefaults()
    expect(view.findComponent({name:'TWatermark'}).exists()).toBe(false)
    enabled = true
    await session.refreshDefaults()
    for (const [id, watermark, realName, account, expected] of [
      ['1','  Internal only  ',' 超级管理员 ',' admin ',['Internal only','admin-超级管理员']],
      ['1','  Internal only  ','陈明','admin',['Internal only','admin-陈明']],
      ['2','第二家企业',' admin ','admin',['第二家企业','admin-admin']],
      ['2','','admin','admin',['admin-admin']],
      ['2','   ','陈明','chenming',['chenming-陈明']],
      ['2','','陈明',' ',['陈明']],
      ['2','Private',' ','',[]],
    ] as const) {
      session.current = {...session.current!, realName, account, tenant:{...session.tenant!, id, watermark}}
      await flushPromises()
      const layer = view.findComponent({name:'TWatermark'})
      expect(layer.exists()).toBe(expected.length > 0)
      if (layer.exists()) expect(layer.props('watermarkContent').map((item:{text:string}) => item.text)).toEqual(expected)
      expect(view.get('#workspace-content').element).toBe(main)
    }
  } finally { view.unmount() }
})

it.each([
  ['CURRENT', 'CURRENT'],
  ['BOTH', 'CURRENT'],
  ['ALL', 'ALL'],
])('switches language using the %s policy without treating the dropdown item as logout-all', async (logoutMode, expectedMode) => {
  const pinia = createPinia()
  const router = createRoutes(pinia, createMemoryHistory())
  const session = useSessionStore(pinia)
  setAccessToken('first')
  http.mockResolvedValueOnce(result({ ...current('0'), logoutMode })).mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({}))
  await router.push('/home')
  vi.stubGlobal('matchMedia', () => ({ matches:false, addEventListener() {}, removeEventListener() {} }))
  const confirm = vi.spyOn(dialogs,'confirmAction').mockRejectedValueOnce('cancel')
    .mockResolvedValue(undefined)
  const view = shallowMount(AdminLayout, { global:{ plugins:[pinia, router], provide:layoutRoute(router) } })
  try {
    const selector = view.findAllComponents(TDropdown)[0]
    const selectLanguage = (code: string) => selector.vm.$emit('click', {value:code})
    const languagePrompt = t('workspace.languageSignOut')
    selectLanguage('en-US')
    expect(confirm).not.toHaveBeenCalled()
    selectLanguage('zh-CN')
    await flushPromises()
    expect(confirm.mock.calls[0][0]).toBe(t('workspace.languageSignOut'))
    expect(localeState.code).toBe('en-US')
    expect(hasAccessToken()).toBe(true)
    expect(http).toHaveBeenCalledTimes(5)
    http.mockResolvedValueOnce(new Response(null, { status:502 }))
    selectLanguage('zh-CN')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/home')
    expect(localeState.code).toBe('en-US')
    expect(hasAccessToken()).toBe(true)
    expect(http).toHaveBeenCalledTimes(6)
    http.mockResolvedValueOnce(result({code:'zh-CN'})).mockResolvedValueOnce(result(true))
    selectLanguage('zh-CN')
    selectLanguage('zh-CN')
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/login'))
    expect(confirm.mock.calls.map(([message]) => message)).toEqual([languagePrompt, languagePrompt, languagePrompt])
    expect(http.mock.calls.slice(6).map(([path]) => path)).toEqual(['/api/v1/account/language','/api/v1/auth/logout'])
    expect(JSON.parse(String(http.mock.calls.at(-1)![1]?.body))).toEqual({ mode:expectedMode })
    expect(localeState.code).toBe('zh-CN')
    expect(localStorage.getItem('luxiu:locale')).toBe('zh-CN')
    expect(session.current).toBeNull()
    expect(hasAccessToken()).toBe(false)
  } finally {
    view.unmount()
    confirm.mockRestore()
    localStorage.removeItem('luxiu:locale')
  }
})
it('restricts the initial password session to the account and installs the newly issued token', async () => {
  const pinia = createPinia()
  const session = useSessionStore(pinia)
  const router = createRoutes(pinia, createMemoryHistory())
  setAccessToken('first')
  http.mockResolvedValueOnce(result(current('0', true)))
  await router.push('/tenants')
  expect(router.currentRoute.value.path).toBe('/account')
  expect(http.mock.calls).toHaveLength(3)
  http.mockResolvedValueOnce(result({ accessToken: 'changed', refreshToken: 'new-password' })).mockResolvedValueOnce(result(current('0')))
    .mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({}))
  await session.changePassword({ newPassword: 'sample' })
  expect(session.refreshToken).toBe('new-password')
  expect(new Headers(http.mock.calls.at(-1)![1]?.headers).get('Authorization')).toBe('Bearer changed')
  await router.push('/tenants')
  expect(router.currentRoute.value.path).toBe('/tenants')
})
it('discards previous queries, menus, options and late responses including 401 on switch', async () => {
  const pinia = createPinia()
  const session = useSessionStore(pinia)
  http.mockResolvedValueOnce(result({ accessToken: 'first', refreshToken: 'first-r', user: current('0') }))
    .mockResolvedValueOnce(result([{ id: '1' }])).mockResolvedValueOnce(result({ first: [] }))
  await session.login({ account: 'Demo', password: 'sample' })
  expect(session.refreshToken).toBe('first-r')
  session.listSearch.users = { filters: { keyword: 'sample' }, page: 1, size: 20 }
  let resolve!: (response: Response) => void
  http.mockImplementationOnce(() => new Promise(done => { resolve = done }))
  const previous = queryScope.value
  queryClient.setQueryData(['page', previous, 'private'], ['first tenant'])
  const old = request('/tenants')
  http.mockResolvedValueOnce(result({ accessToken: 'second', refreshToken: 'second-r' }))
    .mockResolvedValueOnce(result({ ...current('2'), originTenantId:'0', isSuperAdmin:true,
      actingTenant:{ id:'2',name:'Branch' }, permissions:['system.tenants.view','role.view','menus.manage','role.manage'] }))
    .mockResolvedValueOnce(result([{ id: '2' }])).mockResolvedValueOnce(result({ second: [] }))
  await session.changeTenant('2')
  expect(session.refreshToken).toBe('second-r')
  expect(queryScope.value).not.toBe(previous)
  expect(queryClient.getQueryData(['page', previous, 'private'])).toBeUndefined()
  resolve(Response.json({ code: 'AUTH_REQUIRED' }, { status: 401 }))
  await expect(old).rejects.toMatchObject({ name: 'AbortError' })
  expect(session.listSearch).toEqual({})
  expect(session.menus).toEqual([{ id: '2' }])
  expect(session.dicts).toEqual({ second: [] })
  expect(session.isSuperAdmin).toBe(true)
  expect(session.isSystem).toBe(false)
  expect(session.actingTenant?.name).toBe('Branch')
  expect(session.allowed('system.tenants.view')).toBe(true)
  expect(session.allowed('role.manage')).toBe(true)
  expect(session.allowed('role.view')).toBe(true)
  const headers = new Headers(http.mock.calls.at(-1)![1]!.headers)
  expect(headers.get('Accept-Language')).toBe('en-US')
  expect(headers.get('Authorization')).toBe('Bearer second')
  expect(headers.has('X-XSRF-TOKEN')).toBe(false)
  const router = createRoutes(pinia, createMemoryHistory())
  await router.push('/tenants')
  expect(router.currentRoute.value.path).toBe('/tenants')
  activeLanguages.value = [{ code:'fr-FR',name:'Branch language',direction:'LTR' }]
  localeState.texts = { 'common.save':'Branch-only translation' }
  const branchScope = queryScope.value
  http.mockResolvedValueOnce(result({ accessToken: 'host', refreshToken: 'host-r', user: current('0') }))
    .mockResolvedValueOnce(result([{ id: '3' }])).mockResolvedValueOnce(result({ host: [] }))
  await session.changeTenant('0')
  expect(http.mock.calls.filter(([url]) => url.endsWith('/auth/change-tenant'))
    .map(([,opts]) => JSON.parse(String(opts?.body)))).toEqual([{tenantId:'2'},{tenantId:'0'}])
  expect(session.refreshToken).toBe('host-r')
  expect(activeLanguages.value.map(row => row.code)).not.toContain('fr-FR')
  expect(localeState.texts).toEqual({})
  expect(session.isSystem).toBe(true)
  expect(session.actingTenant).toBeFalsy()
  expect(session.menus).toEqual([{id:'3'}])
  expect(session.dicts).toEqual({host:[]})
  expect(queryScope.value).not.toBe(branchScope)
  http.mockResolvedValueOnce(result(true))
  await session.logout()
  expect(session.refreshToken).toBe('')
  expect(hasAccessToken()).toBe(false)
  expect(session.tenant).toBeUndefined()
})
it('uses employee defaults without settings access and drops stale titles and sizes on switch and logout', async () => {
  const session = useSessionStore(createPinia())
  const employee = { ...current('2'), isSuperAdmin:false, permissions:['role.view'], siteTitle:'Branch',
    defaultPageSize:13, maxPageSize:36, tenant:{ id:'2', title:'   ' } }
  http.mockResolvedValueOnce(result({ accessToken:'branch', refreshToken:'branch-r', user:employee }))
    .mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({}))
  await session.login({ account:'Demo', password:'sample' })
  expect(session.siteTitle).toBe('Branch')
  expect(session.brand).toEqual({ title: 'Branch', logoUrl: '' })
  expect(session.pagination).toMatchObject({defaultSize:13,maxSize:36,sizes:[13,20,36]})
  expect(http.mock.calls.slice(2).map(([url]) => url)).toEqual(['/api/v1/auth/login','/api/v1/menus/my','/api/v1/dicts/all'])
  let finish!: (response: Response) => void
  http.mockImplementationOnce(() => new Promise(resolve => { finish = resolve }))
  const late = session.refreshDefaults()
  const next = { ...employee, tenantId:'3', tenant:{id:'3', title:'Brand', logo:'/brand.png'}, defaultPageSize:7, maxPageSize:11 }
  http.mockResolvedValueOnce(result({accessToken:'other',user:next}))
    .mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({}))
  await session.changeTenant('3')
  finish(result(employee))
  await expect(late).rejects.toMatchObject({ name:'AbortError' })
  expect(session.siteTitle).toBe('Brand')
  expect(session.brand).toEqual({ title: 'Brand', logoUrl: '/brand.png' })
  expect(session.pagination).toMatchObject({defaultSize:7,maxSize:11,sizes:[7,11]})
  http.mockResolvedValueOnce(result(true))
  await session.logout()
  expect(session.siteTitle).toBeUndefined()
  expect(session.brand).toEqual({ title: 'LuXiu', logoUrl: '' })
  expect(session.pagination).toMatchObject({defaultSize:20,maxSize:100})
})
it('redirects live 401 and clears the workspace identity', async () => {
  const pinia = createPinia()
  const router = createRoutes(pinia, createMemoryHistory())
  setAccessToken('sample')
  http.mockResolvedValueOnce(result(current('2'))).mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({}))
  await router.push('/roles')
  http.mockResolvedValueOnce(Response.json({ code: 'AUTH_REQUIRED' }, { status: 401 }))
  await expect(request('/roles')).rejects.toMatchObject({status:401})
  await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/login'))
  expect(router.currentRoute.value.query.next).toBe('/roles')
  expect(useSessionStore(pinia).current).toBeNull()
})

it('sends the current locale for each public and authenticated request and keeps structured v1 errors', async () => {
  localeState.code = 'zh-CN'
  http.mockResolvedValueOnce(result({}))
  await request('/auth/tenant-branding')
  expect(new Headers(http.mock.calls.at(-1)![1]?.headers).get('Accept-Language')).toBe('zh-CN')
  localeState.code = 'en-US'
  setAccessToken('sample')
  for (const [code, details] of [
    ['MODEL_VALIDATION_FAILED', { fields: ['name','status'] }],
    ['TENANT_EXPIRED', { tenantId: '9007199254740993' }],
  ] as const) {
    http.mockResolvedValueOnce(Response.json({ code, details, traceId: 'example' }, { status: code === 'TENANT_EXPIRED' ? 403 : 400 }))
    await expect(request('/tenants')).rejects.toMatchObject({ body: { code, details, traceId: 'example' }, message: expect.stringMatching(/^[A-Z]/) })
    expect(new Headers(http.mock.calls.at(-1)![1]?.headers).get('Accept-Language')).toBe('en-US')
  }
})

const unauthorized = () => Response.json({ code: 'UNAUTHORIZED' }, { status: 401 })
function deferredResponse() {
  let resolve!: (response: Response) => void
  const promise = new Promise<Response>(done => { resolve = done })
  return { promise, resolve }
}
it('merges overlapping 401s and reuses the rotated pair for late 401s without changing the original request', async () => {
  const session = useSessionStore(createPinia())
  setAccessToken('a', 'ra')
  const delayed = deferredResponse()
  const renewal = deferredResponse()
  let count = 0
  http.mockImplementation(async (url, init) => {
    if (url.endsWith('/auth/refresh')) {
      count++
      expect(init?.method).toBe('POST')
      expect(new Headers(init?.headers).has('Authorization')).toBe(false)
      expect(JSON.parse(String(init?.body))).toEqual({ refreshToken: 'ra' })
      return renewal.promise
    }
    const auth = new Headers(init?.headers).get('Authorization')
    if (auth === 'Bearer a') return url.endsWith('/positions') ? delayed.promise : unauthorized()
    expect(auth).toBe('Bearer b')
    return result(url)
  })
  const slow = request('/positions')
  const save = request('/roles', { issue: true, method: 'POST', query: { page: 2 }, body: { name: 'Example' } })
  const other = request('/dicts/all')
  await vi.waitFor(() => expect(count).toBe(1))
  renewal.resolve(result({ accessToken: 'b', refreshToken: 'rb' }))
  expect(await Promise.all([save, other])).toEqual(['/api/v1/roles?page=2', '/api/v1/dicts/all'])
  delayed.resolve(unauthorized())
  expect(await slow).toBe('/api/v1/positions')
  expect(count).toBe(1)
  expect(session.refreshToken).toBe('rb')
  const calls = http.mock.calls.filter(([url]) => url.includes('/roles?')).map(([, init]) => init!)
  expect(calls).toHaveLength(2)
  expect(calls[1].method).toBe('POST')
  expect(calls[1].body).toBe(calls[0].body)
  const key = (init: RequestInit) => new Headers(init.headers).get('Idempotency-Key')
  expect(key(calls[0])).toBeTruthy()
  expect(key(calls[1])).toBe(key(calls[0]))
  http.mockResolvedValueOnce(unauthorized()).mockResolvedValueOnce(result({ accessToken: 'c', refreshToken: 'rc' })).mockResolvedValueOnce(result(true))
  await request('/users')
  expect(JSON.parse(String(http.mock.calls.at(-2)![1]?.body))).toEqual({ refreshToken: 'rb' })
  expect(session.refreshToken).toBe('rc')
})

it.each(['expired', 'invalid', 'empty', 'network'])('clears both tokens and returns to login with the original route when renewal fails (%s)', async failure => {
  const pinia = createPinia()
  const session = useSessionStore(pinia)
  const router = createRoutes(pinia, createMemoryHistory())
  setAccessToken('a', 'ra')
  http.mockResolvedValueOnce(result(current('2'))).mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({ sample: [] }))
  await router.push('/roles?keyword=test')
  http.mockResolvedValueOnce(unauthorized())
  if (failure === 'expired') http.mockResolvedValueOnce(Response.json({ code: 'REFRESH_TOKEN_EXPIRED' }, { status: 401 }))
  if (failure === 'invalid') http.mockResolvedValueOnce(Response.json({ code: 'REFRESH_TOKEN_INVALID' }, { status: 401 }))
  if (failure === 'empty') http.mockResolvedValueOnce(result({ accessToken: 'b' }))
  if (failure === 'network') http.mockRejectedValueOnce(new Error('Offline'))
  await expect(request('/roles')).rejects.toBeInstanceOf(Error)
  await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/login'))
  expect(router.currentRoute.value.query.next).toBe('/roles?keyword=test')
  expect(session.current).toBeNull()
  expect(session.dicts).toEqual({})
  expect(session.refreshToken).toBe('')
  expect(hasAccessToken()).toBe(false)
  expect(sessionStorage.getItem('luxiu:v1:tokens')).toBeNull()
  expect(http.mock.calls.filter(([url]) => url.endsWith('/auth/refresh'))).toHaveLength(1)
})
it('never refreshes on public calls or logout and never loops on a second 401', async () => {
  setAccessToken('a','ra')
  for (const path of ['/auth/forgot','/auth/confirm-email','/auth/recover','/auth/login','/auth/login/select-tenant','/auth/login/verify-totp','/auth/captcha','/auth/captcha/verify','/auth/tenant-branding','/auth/refresh','/auth/logout']) {
    const calls = http.mock.calls.length
    http.mockResolvedValueOnce(unauthorized())
    await expect(request(path)).rejects.toMatchObject({ status: 401 })
    expect(http.mock.calls).toHaveLength(calls + 1)
    expect(new Headers(http.mock.calls.at(-1)![1]?.headers).has('Authorization')).toBe(path === '/auth/logout')
  }
  setAccessToken('a', 'ra')
  const calls = http.mock.calls.length
  http.mockResolvedValueOnce(unauthorized()).mockResolvedValueOnce(result({ accessToken: 'b', refreshToken: 'rb' })).mockResolvedValueOnce(unauthorized())
  await expect(request('/roles')).rejects.toMatchObject({ status: 401 })
  expect(http.mock.calls).toHaveLength(calls + 3)
  expect(hasAccessToken()).toBe(false)
})
it('does not replay across a tenant boundary or let late renewal replace the next identity', async () => {
  const session = useSessionStore(createPinia())
  setAccessToken('a','ra')
  const renewal = deferredResponse()
  http.mockResolvedValueOnce(unauthorized()).mockReturnValueOnce(renewal.promise)
  const first = request('/users')
  await vi.waitFor(() => expect(http.mock.calls.at(-1)![0]).toBe('/api/v1/auth/refresh'))
  setAccessToken('tenant-b','rb')
  renewal.resolve(result({ accessToken: 'old', refreshToken: 'stale' }))
  await expect(first).rejects.toMatchObject({ name: 'AbortError' })
  expect(session.refreshToken).toBe('rb')
  expect(http.mock.calls.at(-1)![0]).toBe('/api/v1/auth/refresh')
})
it('cancelling one request does not cancel another page’s renewal or replay cancelled work', async () => {
  setAccessToken('a','ra')
  const renewal = deferredResponse()
  const controller = new AbortController()
  http.mockResolvedValueOnce(unauthorized()).mockResolvedValueOnce(unauthorized()).mockReturnValueOnce(renewal.promise).mockResolvedValueOnce(result(true))
  const first = request('/users', { signal: controller.signal })
  const second = request('/roles')
  await vi.waitFor(() => expect(http.mock.calls.at(-1)![0]).toBe('/api/v1/auth/refresh'))
  controller.abort()
  renewal.resolve(result({ accessToken: 'b', refreshToken: 'rb' }))
  await expect(first).rejects.toMatchObject({ name: 'AbortError' })
  expect(await second).toBe(true)
  expect(http.mock.calls.filter(([url]) => url.endsWith('/users'))).toHaveLength(1)
})

it('sends unregistered prefixed links to the missing page without redirecting or loading a session', async () => {
  const router = createRoutes(createPinia(),createMemoryHistory())
  http.mockClear()
  for (const signedIn of [false,true]) {
    if (signedIn) setAccessToken('active')
    for (const path of ['/t/depts', '/p/login', '/t/roles/123', '/t/inbox/notices/123?from=mail#section']) {
      await router.push(path)
      expect(router.currentRoute.value.name).toBe('missing')
      expect(router.currentRoute.value.fullPath).toBe(path)
    }
  }
  expect(http).not.toHaveBeenCalled()
})

it('keeps the authenticated workspace on a temporary navigation outage and respects an empty recovery',async () => {
  const pinia = createPinia()
  const router = createRoutes(pinia,createMemoryHistory())
  const session = useSessionStore(pinia)
  setAccessToken('example')
  http.mockResolvedValueOnce(result(current('2'))).mockResolvedValueOnce(new Response(null,{ status:502 })).mockResolvedValueOnce(result({}))
  await router.push('/roles')
  expect(router.currentRoute.value.path).toBe('/roles')
  expect(session.menuUnavailable).toBe(true)
  http.mockResolvedValueOnce(result([]))
  await session.reloadMenus()
  expect(session.menuUnavailable).toBe(false)
  expect(session.menus).toEqual([])
  expect(hasAccessToken()).toBe(true)
})

it('does not persist a preference for a switched tenant and sends the requested logout mode', async()=>{
  const store = useSessionStore(createPinia())
  setAccessToken('sample')
  http.mockResolvedValueOnce(result({...current('2'),originTenantId:'1',logoutMode:'ALL',sessionAdmin:'SELF'}))
    .mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({}))
  await store.refresh()
  http.mockResolvedValueOnce(result(true))
  expect(await store.logout('ALL','zh-CN')).toBe(true)
  expect(http.mock.calls.slice(5).map(([url])=>url)).toEqual(['/api/v1/auth/logout'])
  expect(JSON.parse(String(http.mock.calls[5][1]?.body))).toEqual({mode:'ALL'})
  expect(store.current).toBeNull()
})

it.each([true, false])('resolves notice links after restoring the session (manager=%s)', async manager => {
  const router = createRoutes(createPinia(), createMemoryHistory())
  setAccessToken('active', 'renew')
  http.mockResolvedValueOnce(result({ ...current('2'), permissions: manager ? ['notice.view'] : [] }))
    .mockResolvedValueOnce(result([])).mockResolvedValueOnce(result({}))
  await router.push('/notices/123')
  expect(router.currentRoute.value.fullPath).toBe(manager ? '/notices?detail=123' : '/messages?category=NOTICE&detail=123')
  await router.push('/notices/mine')
  expect(router.currentRoute.value.fullPath).toBe('/messages?category=NOTICE')
  for (const link of ['/notices/mine/123', '/notices/mine?detail=123']) {
    await router.push(link)
    expect(router.currentRoute.value.fullPath).toBe('/messages?category=NOTICE&detail=123')
  }
  await router.push('/notices/manage/123')
  expect(router.currentRoute.value.fullPath).toBe(manager ? '/notices?detail=123' : '/home')
})
