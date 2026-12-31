import { createPinia, disposePinia, setActivePinia, type Pinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { MessagePlugin } from 'tdesign-vue-next'
import { mockTransport } from './mockTransport'
import { getAccessToken, getRefreshToken, loadApiConfiguration, request, setAccessToken } from '../src/utils/apiClient'
import { useSessionStore } from '../src/modules/tenancy/composables/sessionStore'
import Login from '../src/modules/tenancy/pages/AccountLoginPage.vue'
import Callback from '../src/modules/tenancy/pages/OAuthCallbackPage.vue'
import { t } from '../src/modules/configuration/composables/messageStore'

const config = 'API_BASE_URL=/api\nPAGE_DEFAULT_SIZE=20\nPAGE_MAX_SIZE=100\nPAGE_SIZE_OPTIONS=20,100\nTENANT_SEARCH_SIZE=10\nWORKBENCH_RECENT_SIZE=5'
const transport = vi.fn<(path: string, init: RequestInit) => Promise<Response>>()
const ok = (data: unknown) => Response.json({ code:'OK', data })
const postBodies = (path: string) => transport.mock.calls.filter(([key]) => key === path).map(([, init]) => JSON.parse(String(init.body)))
const tenant = '9007199254740993'
const choose = {
  requiresTenantSelection: true, selectionToken: 'choose-once',
  tenantChoices: [{ tenantId:'0', name:'系统管理', code:'' }, { tenantId:tenant, name:'杭州澄海文化展览运营中心', code:'internal-code' }],
}
const verify = { requiresTwoFactor: true, twoFactorToken: 'verify-once' }
function signed(id = tenant, mustChangePassword = false) {
  return {
    accessToken:'issued-access', refreshToken:'issued-refresh', expiresIn:300, refreshExpiresIn:1800,
    user: { tenantId:id, originTenantId:id, userId:'22', tenant:{ id }, account:'wang', mustChangePassword },
  }
}
const credentials = { account:'wang@example.org', password:'sample' }
let pinia: Pinia
let ldap: boolean
let captcha: number | undefined
beforeEach(async () => {
  pinia = createPinia()
  setActivePinia(pinia)
  ldap = false
  captcha = undefined
  transport.mockReset()
  setAccessToken('')
  vi.stubGlobal('fetch', mockTransport(async (url, init) => {
    if (url.includes('/config/.env')) return new Response(config)
    const path = url.replace(/^\/api\/v1/, '')
    if (path === '/auth/tenant-branding') return ok({ matched:false, title:'Workspace', captchaEnabled:captcha !== undefined })
    if (path === '/auth/captcha' && captcha !== undefined) return ok({ captchaId:String(++captcha), imageBase64:'data:image/png;base64,YQ==', expiresIn:180 })
    if (path === '/auth/providers') return ok({ providers:ldap ? [{ providerType:'LDAP', id:'42', name:'企业目录' }] : [] })
    if (path.startsWith('/languages/active') || path === '/menus/my') return ok([])
    if (path === '/account/language' || path === '/dicts/all') return ok({})
    return transport(path, init)
  }))
  await loadApiConfiguration()
})
enableAutoUnmount(afterEach)
afterEach(() => {
  disposePinia(pinia)
  setAccessToken('')
  sessionStorage.removeItem('luxiu.oauth')
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})
async function start(callback = false) {
  const router = createRouter({
    history:createMemoryHistory(),
    routes:['/login','/oauth/callback','/home','/account','/reports'].map(path => ({
      path, component:{ template:'<div />' }, meta:{ titleKey:'common.account' },
    })),
  })
  if (callback) sessionStorage.setItem('luxiu.oauth', JSON.stringify({ state:'matching', providerId:'15', bind:false }))
  await router.push(callback ? '/oauth/callback?code=once&state=matching' : '/login?next=/reports')
  const view = mount(callback ? Callback : Login, { global:{ plugins:[pinia,router] }, attachTo:document.body })
  await flushPromises()
  if (!callback) {
    if (ldap) {
      await view.findAll('.login-method button')[1].trigger('click')
      expect(view.find('.login-forgot').exists()).toBe(true)
    }
    await view.get('#login-username').setValue(credentials.account)
    await view.get('#login-password').setValue(credentials.password)
    if (captcha !== undefined) await view.get('#login-captcha').setValue('4567')
    await view.get('form').trigger('submit')
    await flushPromises()
  }
  return { view, router, session:useSessionStore() }
}

it('先列出已验密的名称，再校验动态口令，最后一次性保存会话并回到原路由', async () => {
  transport.mockResolvedValueOnce(ok({ ...choose, ...verify, ...signed() })).mockResolvedValueOnce(ok(verify)).mockResolvedValueOnce(ok(signed()))
  const { view, session, router } = await start()
  expect(postBodies('/auth/login')).toEqual([credentials])
  expect(view.findAll('.workspace-choice').map(el => el.text())).toEqual(choose.tenantChoices.map(c => c.name))
  expect(view.html()).not.toMatch(/9007199254740993|internal-code|choose-once|verify-once|issued-access/)
  expect(view.find('#login-password').exists()).toBe(false)
  expect(getAccessToken()).toBe('')
  expect(session.current).toBeNull()
  expect(JSON.stringify(pinia.state.value)).not.toMatch(/choose-once|verify-once|internal-code|9007199254740993/)
  const choice = view.findAll('.workspace-choice')[1]
  await Promise.all([choice.trigger('click'), choice.trigger('click')])
  await flushPromises()
  expect(postBodies('/auth/login/select-tenant')).toEqual([{ selectionToken:choose.selectionToken, tenantId:tenant }])
  expect(session.current).toBeNull()
  expect(getRefreshToken()).toBe('')
  expect(JSON.stringify([pinia.state.value, localStorage, sessionStorage, router.currentRoute.value.fullPath])).not.toMatch(/choose-once|verify-once/)
  const input = view.get('#login-totp')
  expect(input.attributes()).toMatchObject({ type:'text', inputmode:'numeric', autocomplete:'one-time-code' })
  await input.setValue('0012')
  await view.get('form').trigger('submit')
  expect(view.get('[role=alert]').text()).toBe(t('identity.login.enterAuthenticatorCode'))
  expect(postBodies('/auth/login/verify-totp')).toEqual([])
  await input.setValue('001234')
  await input.trigger('keydown.enter')
  await flushPromises()
  expect(postBodies('/auth/login/verify-totp')).toEqual([{ twoFactorToken:verify.twoFactorToken, code:'001234' }])
  expect(transport.mock.calls.every(([, init]) => !new Headers(init.headers).has('Authorization'))).toBe(true)
  expect(session.current?.tenantId).toBe(tenant)
  expect(session.loginStep).toBeUndefined()
  expect(getAccessToken()).toBe('issued-access')
  expect(getRefreshToken()).toBe('issued-refresh')
  expect(router.currentRoute.value.path).toBe('/reports')
  await session.continueSignIn('001234')
  expect(transport).toHaveBeenCalledTimes(3)
})

it('宿主选择保留字符串零，首次登录仍必须先改密', async () => {
  transport.mockResolvedValueOnce(ok(choose)).mockResolvedValueOnce(ok(signed('0', true)))
  const { view, router } = await start()
  await view.get('.workspace-choice').trigger('click')
  await flushPromises()
  expect(postBodies('/auth/login/select-tenant')).toEqual([{ selectionToken:choose.selectionToken, tenantId:'0' }])
  expect(router.currentRoute.value.path).toBe('/account')
})

it.each(['ldap','oauth'])('%s 回调同样在口令验证完成后签发，身份验证过程不持久化', async source => {
  ldap = source === 'ldap'
  transport.mockResolvedValueOnce(ok(verify)).mockResolvedValueOnce(ok(signed()))
  const { view, session, router } = await start(!ldap)
  expect(postBodies(ldap ? '/auth/ldap' : '/auth/oauth/15/callback')).toEqual([ldap ? { ...credentials, providerId:'42' } : { code:'once', state:'matching' }])
  expect(sessionStorage.getItem('luxiu.oauth')).toBeNull()
  expect(getAccessToken()).toBe('')
  expect(view.find('#login-totp').exists()).toBe(true)
  await view.get('#login-totp').setValue('002006')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(session.current?.userId).toBe('22')
  expect(router.currentRoute.value.path).toBe(ldap ? '/reports' : '/home')
})

it.each(['tenant','totp','oauth'])('%s 失败只消费一次临时凭证，并回到无密码登录态', async kind => {
  const message = vi.spyOn(MessagePlugin,'error').mockImplementation(vi.fn())
  const selecting = kind === 'tenant'
  transport.mockResolvedValueOnce(ok(selecting ? choose : verify)).mockResolvedValueOnce(
    Response.json({ code:'REQUEST_ERROR', details:{ reason:selecting ? 'LOGIN_FAILED' : 'TOTP_INVALID' } }, { status:selecting ? 401 : 400 }))
  const { view, session, router } = await start(kind === 'oauth')
  if (selecting) await view.get('.workspace-choice').trigger('click')
  else {
    await view.get('#login-totp').setValue('123456')
    await view.get('form').trigger('submit')
  }
  await flushPromises()
  const failure = t(selecting ? 'identity.login.restartVerification' : 'identity.login.invalidAuthenticatorCode')
  if (kind === 'oauth') expect(message).toHaveBeenCalledWith(failure)
  else {
    expect(view.get('.login-alert').text()).toBe(failure)
    expect(view.get<HTMLInputElement>('#login-password').element.value).toBe('')
  }
  expect(router.currentRoute.value.path).toBe('/login')
  expect(session.loginStep).toBeUndefined()
  await session.continueSignIn(selecting ? 0 : '123456')
  expect(transport).toHaveBeenCalledTimes(2)
  expect(getAccessToken()).toBe('')
})

it.each([choose, verify])('临时凭证两分钟过期，取消或页面卸载即清除', async pending => {
  vi.useFakeTimers({ toFake:['setTimeout','clearTimeout','Date'] })
  const session = useSessionStore()
  transport.mockImplementation(async () => ok(pending))
  await session.login(credentials)
  vi.advanceTimersByTime(119999)
  expect(session.loginStep).toBeDefined()
  vi.advanceTimersByTime(1)
  expect(session.loginStep).toBeUndefined()
  expect(session.signInFailure).toBe('identity.login.restartVerification')
  await session.login(credentials)
  session.cancelSignIn()
  await session.continueSignIn(0)
  expect(transport).toHaveBeenCalledTimes(2)
  expect(session.signInFailure).toBe('')
  vi.useRealTimers()
  const { view } = await start()
  view.unmount()
  await session.continueSignIn('123456')
  expect(session.loginStep).toBeUndefined()
  expect(transport).toHaveBeenCalledTimes(3)
})

it.each([{ accessToken:'incomplete' }, { ...signed(), user:null }, { ...signed(), refreshToken:'' },
  { ...signed(), requiresTwoFactor:true }, { ...signed(), requiresTenantSelection:true }, { ...signed(), bound:true }])(
  '缺少完整凭证、挑战信息或仅绑定成功均拒绝签发 %#', async item => {
    transport.mockResolvedValueOnce(ok(item))
    const session = useSessionStore()
    await expect(session.login(credentials)).rejects.toThrow()
    expect(getAccessToken()).toBe('')
    expect(session.current).toBeNull()
    expect(session.loginStep).toBeUndefined()
  })

it('跨空间错配、同口令重复提交及旧请求晚到均不能替换登录身份', async () => {
  const session = useSessionStore()
  transport.mockResolvedValueOnce(ok(choose)).mockResolvedValueOnce(ok(verify)).mockResolvedValueOnce(ok(signed('0')))
  await session.login(credentials)
  await session.continueSignIn(1)
  await Promise.all([session.continueSignIn('000000'), session.continueSignIn('000000')])
  expect(session.current).toBeNull()
  expect(getAccessToken()).toBe('')
  expect(transport).toHaveBeenCalledTimes(3)
  let resolve!: (value: Response) => void
  transport.mockImplementationOnce(() => new Promise(done => { resolve = done }))
  const delayed = session.login(credentials)
  await vi.waitFor(() => expect(resolve).toBeDefined())
  session.clear()
  resolve(ok(choose))
  await expect(delayed).rejects.toMatchObject({ name:'AbortError' })
  expect(session.loginStep).toBeUndefined()
})

it('本人动态口令操作遭遇 401 后退回登录，不刷新会话或自动重放', async () => {
  setAccessToken('session', 'refresh')
  transport.mockResolvedValueOnce(Response.json({ code:'AUTH_REQUIRED' }, { status:401 }))
  await expect(request('/account/totp/enable', { method:'POST', body:{ currentPassword:'sample', code:'000001' } })).rejects.toMatchObject({ status:401 })
  expect(transport).toHaveBeenCalledTimes(1)
  expect(getAccessToken()).toBe('')
})

it('休眠后凭证超时，返回登录页重新取图，不会对失效凭证发起请求', async () => {
  const now = Date.now()
  captcha = 0
  transport.mockResolvedValueOnce(ok(verify))
  const { view, session } = await start()
  vi.spyOn(Date,'now').mockReturnValue(now + 121_000)
  document.dispatchEvent(new Event('visibilitychange'))
  await flushPromises()
  expect(view.find('#login-totp').exists()).toBe(false)
  expect(captcha).toBe(2)
  expect(view.get<HTMLInputElement>('#login-captcha').element.value).toBe('')
  expect(view.get('.login-alert').text()).toBe(t('identity.login.restartVerification'))
  expect(session.loginStep).toBeUndefined()
  await session.continueSignIn('001234')
  expect(transport).toHaveBeenCalledOnce()
})
it('只显示可读候选名称，取消后不保留密码或待选身份', async () => {
  transport.mockResolvedValueOnce(ok({ ...choose, tenantChoices:[
    { tenantId:'0', name:'', code:'' },
    { tenantId:tenant, name:tenant, code:'private' },
  ] }))
  const { view, session } = await start()
  expect(view.html()).not.toContain(tenant)
  expect(view.findAll('.workspace-choice').map(b => b.text())).toEqual([t('identity.login.systemWorkspace'), '—'])
  await view.get('.login-verification > button').trigger('click')
  await flushPromises()
  expect(session.loginStep).toBeUndefined()
  expect(view.get<HTMLInputElement>('#login-password').element.value).toBe('')
  await session.continueSignIn(1)
  expect(transport).toHaveBeenCalledOnce()
})
