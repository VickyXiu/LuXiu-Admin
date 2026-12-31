import { DOMWrapper, enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { createPinia, disposePinia, setActivePinia, type Pinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { nextTick } from 'vue'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { MessagePlugin } from 'tdesign-vue-next'
import { ApiError, request, type Row } from '../src/utils/apiClient'
import { pageStateKey, type EditGuard } from '../src/hooks/workspaceState'
import { useSessionStore } from '../src/modules/tenancy/composables/sessionStore'
import { t } from '../src/modules/configuration/composables/messageStore'
import ProfilePage from '../src/modules/tenancy/pages/ProfilePage.vue'
import TotpSettings from '../src/modules/tenancy/components/TotpSettings.vue'

const { copy, draw } = vi.hoisted(() => ({ copy:vi.fn(), draw:vi.fn() }))
vi.mock('../src/utils/apiClient', async original => ({
  ...await original<typeof import('../src/utils/apiClient')>(), request:vi.fn(),
}))
vi.mock('@vueuse/core', async original => ({
  ...await original<typeof import('@vueuse/core')>(), useClipboard:() => ({ copy }),
}))
vi.mock('qrcode', () => ({ default:{ toCanvas:draw } }))
const api = vi.mocked(request as (url:string, options?:Row) => Promise<unknown>)
const setup = { secret:'SAMPLEONLY', otpauthUri:'otpauth://totp/sample?secret=SAMPLEONLY', accountName:'sample', issuer:'Workspace' }
const failure = (reason:string) => new ApiError(400, { code:'REQUEST_ERROR', details:{ reason } })
let pinia: Pinia
let guards: Set<EditGuard>
beforeEach(() => {
  pinia = createPinia()
  setActivePinia(pinia)
  guards = new Set()
  useSessionStore().current = {
    tenantId:'0', originTenantId:'0', tenant:{ id:'0', name:'Workspace', code:'' }, userId:'5',
    account:'alex', realName:'Alex', accountType:999, isSuperAdmin:true, mustChangePassword:false,
    permissions:[], directPermissions:[], logoutMode:'BOTH', sessionAdmin:'BOTH',
    canSwitchTenant:true, watermarkConfig:{ enabled:false },
  }
  vi.spyOn(MessagePlugin,'success').mockImplementation(vi.fn())
  vi.spyOn(MessagePlugin,'warning').mockImplementation(vi.fn())
  api.mockReset()
  copy.mockReset()
  draw.mockReset()
})
enableAutoUnmount(afterEach)
afterEach(() => {
  disposePinia(pinia)
  vi.useRealTimers()
  vi.restoreAllMocks()
  document.body.innerHTML = ''
})
function render() {
  return mount(TotpSettings, { props:{ disabled:false }, attachTo:document.body,
    global:{ plugins:[pinia], provide:{ [pageStateKey]:{ guards } } } })
}
function dialog() {
  return new DOMWrapper(document.querySelector<HTMLElement>('#totp-change')!)
}
async function submit(code = '001234', password = 'sample') {
  const form = dialog()
  await form.get('#totp-password').setValue(password)
  await form.get('#totp-code').setValue(code)
  await form.trigger('submit')
  await flushPromises()
}
async function begin(enabled = false) {
  api.mockResolvedValueOnce({ enabled })
  if (!enabled) api.mockResolvedValueOnce(setup)
  const view = render()
  await flushPromises()
  expect(view.text()).toContain(t(enabled ? 'status.ENABLED' : 'status.DISABLED'))
  await view.get('button').trigger('click')
  await flushPromises()
  if (!enabled) await vi.waitFor(() => expect(draw).toHaveBeenCalled())
  return view
}

it('个人中心代管时禁止本人操作，切回本人后只读取状态，强制改密时不挂载', async () => {
  const session = useSessionStore()
  const original = session.current!
  session.current = { ...original, tenantId:'78', actingTenant:{ id:'78', name:'企业', code:'branch' } }
  const router = createRouter({ history:createMemoryHistory(), routes:[{ path:'/account', component:ProfilePage }] })
  await router.push('/account')
  api.mockImplementation(async path => path === '/account/profile' ? { realName:'Alex' } : { enabled:false })
  const view = mount(ProfilePage,{ global:{ plugins:[pinia,router], stubs:{ ProfileAvatar:true, AccountBindings:true, SysDict:true } } })
  await flushPromises()
  const card = view.get('.totp-settings')
  expect(card.text()).toContain(t('identity.account.totpSelfOnly'))
  expect(card.get('button').attributes('disabled')).toBeDefined()
  expect(api.mock.calls.map(([url])=>url)).toEqual(['/account/profile'])
  session.current = original
  await flushPromises()
  expect(api.mock.calls.map(([url])=>url)).toEqual(['/account/profile','/account/totp'])
  expect(card.get('button').attributes('disabled')).toBeUndefined()
  session.current = { ...original, mustChangePassword:true }
  await nextTick()
  expect(view.find('.totp-settings').exists()).toBe(false)
})

it('设置只发无请求体 POST，复用本地二维码，复制需用户触发，启用后销毁密钥并提示等待下一个口令', async () => {
  const view = await begin()
  expect(api.mock.calls[1][0]).toBe('/account/totp/setup')
  expect(api.mock.calls[1][1]?.method).toBe('POST')
  expect(api.mock.calls[1][1]).not.toHaveProperty('body')
  expect(draw).toHaveBeenCalledWith(expect.any(HTMLCanvasElement), setup.otpauthUri, expect.objectContaining({ margin:4 }))
  expect(dialog().html()).not.toContain('otpauth:')
  expect(dialog().get('code').text()).toBe(setup.secret)
  expect(copy).not.toHaveBeenCalled()
  await dialog().get('button').trigger('click')
  expect(copy).toHaveBeenCalledWith(setup.secret)
  expect(dialog().get('#totp-code').attributes()).toMatchObject({ type:'text', inputmode:'numeric', autocomplete:'one-time-code' })
  await submit('0123','')
  expect(dialog().findAll('[role=alert]')).toHaveLength(2)
  expect(api).toHaveBeenCalledTimes(2)
  api.mockResolvedValueOnce({ enabled:true })
  await submit()
  expect(api).toHaveBeenLastCalledWith('/account/totp/enable',expect.objectContaining({ method:'POST',body:{ currentPassword:'sample', code:'001234' } }))
  expect(document.querySelector('#totp-change')).toBeNull()
  expect(document.body.textContent).not.toContain(setup.secret)
  expect(JSON.stringify([localStorage,sessionStorage,pinia.state.value])).not.toContain(setup.secret)
  expect(view.text()).toContain(t('status.ENABLED'))
  expect(view.text()).toContain(t('identity.account.totpNext'))
})
it.each(['reason', 'code'])('密码错误取自 %s 时保留尚未消费的二维码，清空输入并标注当前密码', async source => {
  await begin()
  api.mockRejectedValueOnce(source === 'reason' ? failure('CURRENT_PASSWORD_INVALID')
    : new ApiError(400, { code:'CURRENT_PASSWORD_INVALID' }))
  await submit()
  expect(dialog().get('#totp-password-error').text()).toBe(t('error.CURRENT_PASSWORD_INVALID'))
  expect(dialog().get<HTMLInputElement>('#totp-password').element.value).toBe('')
  expect(dialog().get<HTMLInputElement>('#totp-code').element.value).toBe('')
  expect(dialog().get('code').text()).toBe(setup.secret)
  api.mockResolvedValueOnce({ enabled:true })
  await submit('999999','corrected')
  expect(api.mock.calls.filter(([u])=>u.endsWith('/setup'))).toHaveLength(1)
  expect(document.querySelector('#totp-change')).toBeNull()
})
it.each(['TOTP_INVALID','TOTP_SETUP_EXPIRED'])('启用失败 %s 后必须重新扫码，旧设置不得留存', async reason => {
  const view = await begin()
  api.mockRejectedValueOnce(failure(reason))
  await submit()
  expect(view.text()).toContain(t('identity.account.totpSetupExpired'))
  if (reason === 'TOTP_INVALID') expect(view.text()).toContain(t('identity.account.totpInvalid'))
  expect(document.querySelector('canvas')).toBeNull()
  expect(document.body.textContent).not.toContain(setup.secret)
  expect(api).toHaveBeenCalledTimes(3)
  api.mockResolvedValueOnce({ ...setup, secret:'NEWONLY', otpauthUri:'otpauth://totp/example?secret=NEWONLY' })
  await view.get('button').trigger('click')
  await flushPromises()
  expect(dialog().get('code').text()).toBe('NEWONLY')
})
it('关闭不再发 setup，动态口令错误可重填，提交时页签受保护', async () => {
  const view = await begin(true)
  expect(draw).not.toHaveBeenCalled()
  expect(dialog().find('code').exists()).toBe(false)
  api.mockRejectedValueOnce(failure('TOTP_INVALID'))
  await submit()
  expect(dialog().get('#totp-code-error').text()).toBe(t('identity.account.totpInvalid'))
  let done!: (r:unknown) => void
  api.mockImplementationOnce(()=>new Promise(resolve => { done = resolve }))
  await submit('000067')
  await dialog().trigger('submit')
  expect([...guards].some(g=>g.pending())).toBe(true)
  expect(api.mock.calls.map(([path])=>path)).toEqual(['/account/totp','/account/totp/disable','/account/totp/disable'])
  expect(api.mock.calls.at(-1)?.[1]?.body).toEqual({ currentPassword:'sample', code:'000067' })
  done({ enabled:false })
  await flushPromises()
  expect(view.text()).toContain(t('status.DISABLED'))
  expect([...guards].some(g=>g.pending())).toBe(false)
})
it('状态查询不会触发提交守卫，409 刷新最新状态，429 不自动重试', async () => {
  let done!: (r:unknown) => void
  api.mockImplementationOnce(()=>new Promise(resolve => { done = resolve }))
  const view = render()
  expect([...guards].some(g=>g.pending())).toBe(false)
  done({ enabled:false })
  await flushPromises()
  api.mockRejectedValueOnce(new ApiError(409, {})).mockResolvedValueOnce({ enabled:true })
  await view.get('button').trigger('click')
  await flushPromises()
  expect(view.text()).toContain(t('status.ENABLED'))
  await view.get('button').trigger('click')
  await flushPromises()
  vi.useFakeTimers({ toFake:['setTimeout','clearTimeout','Date'] })
  api.mockRejectedValueOnce(new ApiError(429, { code:'LOGIN_WAIT' }, '3'))
  await submit()
  expect(dialog().get('[role=alert]').text()).toBeTruthy()
  await submit('112233')
  expect(api).toHaveBeenCalledTimes(4)
  await vi.advanceTimersByTimeAsync(3000)
  expect(api).toHaveBeenCalledTimes(4)
  api.mockResolvedValueOnce({ enabled:false })
  await submit('112233')
  expect(api).toHaveBeenCalledTimes(5)
})
it('二维码本地生成失败仍可手动录入，取消立即清除密钥', async () => {
  draw.mockRejectedValueOnce(new Error('canvas'))
  await begin()
  await flushPromises()
  expect(document.querySelector('canvas')).toBeNull()
  expect(dialog().get('code').text()).toBe(setup.secret)
  const footer = new DOMWrapper(document.querySelector<HTMLElement>('.t-dialog__footer')!)
  await footer.get('button').trigger('click')
  await flushPromises()
  expect(document.body.textContent).not.toContain(setup.secret)
})
it('会话切到代管、关闭页面和本地五分钟过期均销毁二维码与密码', async () => {
  vi.useFakeTimers({ toFake:['setTimeout','clearTimeout','Date'] })
  const view = await begin()
  await dialog().get('#totp-password').setValue('pending')
  await vi.advanceTimersByTimeAsync(300000)
  expect(view.text()).toContain(t('identity.account.totpSetupExpired'))
  expect(document.querySelector('#totp-change')).toBeNull()
  vi.useRealTimers()
  api.mockResolvedValueOnce(setup)
  await view.get('button').trigger('click')
  await flushPromises()
  expect(document.querySelector('#totp-change')).toBeTruthy()
  const session = useSessionStore()
  session.current = { ...session.current!, tenantId:'56', actingTenant:{ id:'56',name:'Other',code:'' } }
  await nextTick()
  expect(document.body.textContent).not.toContain(setup.secret)
  expect(view.text()).toContain(t('identity.account.totpSelfOnly'))
  view.unmount()
  expect(document.querySelector('#totp-change')).toBeNull()
})

it('首次强制改密提交时不提前读取二次验证状态，跳转前释放密码表单保护', async () => {
  const session = useSessionStore()
  session.current = { ...session.current!, mustChangePassword:true }
  const router = createRouter({
    history:createMemoryHistory(),
    routes:[{ path:'/account', component:ProfilePage }, { path:'/home', component:{ template:'<p />' } }],
  })
  await router.push('/account')
  api.mockResolvedValue({ realName:'Alex' })
  const view = mount(ProfilePage, { global:{ plugins:[pinia,router], provide:{ [pageStateKey]:{ guards } },
    stubs:{ ProfileAvatar:true, AccountBindings:true, SysDict:true } } })
  await flushPromises()
  expect(view.find('.totp-settings').exists()).toBe(false)
  vi.spyOn(session,'changePassword').mockImplementation(async () => {
    session.current = { ...session.current!, mustChangePassword:false }
    await nextTick()
    return session.current
  })
  const verify = vi.fn(() => {
    expect(api.mock.calls.filter(([u]) => u.startsWith('/account/totp'))).toHaveLength(0)
    expect([...guards].some(g => g.pending() || g.dirty())).toBe(false)
    expect(view.find('.totp-settings').exists()).toBe(false)
  })
  router.beforeEach(verify)
  for (const input of view.findAll('input[autocomplete="new-password"]')) await input.setValue('replacement')
  await view.get('form').trigger('submit')
  await flushPromises()
  expect(verify).toHaveBeenCalledOnce()
  expect(router.currentRoute.value.path).toBe('/home')
})
it('本人状态不可读时可重试，代管被拒后不泄漏设置或继续发起设置', async () => {
  api.mockRejectedValueOnce(new ApiError(500, {})).mockRejectedValueOnce(new ApiError(403, {}))
  const view = render()
  await flushPromises()
  expect(view.get('button').attributes('disabled')).toBeDefined()
  const retry = view.findAll('button')[1]
  expect(retry.text()).toBe(t('common.retry'))
  await retry.trigger('click')
  await flushPromises()
  expect(view.text()).toContain(t('identity.account.totpSelfOnly'))
  expect(view.get('button').attributes('disabled')).toBeDefined()
  expect(api.mock.calls.map(([path])=>path)).toEqual(['/account/totp','/account/totp'])
})
it('恢复前台校准五分钟期限，页面隐藏关闭后不保留绑定材料', async () => {
  const now = Date.now()
  const view = await begin()
  vi.spyOn(Date,'now').mockReturnValue(now + 301_000)
  document.dispatchEvent(new Event('visibilitychange'))
  await nextTick()
  expect(view.text()).toContain(t('identity.account.totpSetupExpired'))
  expect(document.querySelector('#totp-change')).toBeNull()
  api.mockResolvedValueOnce(setup)
  await view.get('button').trigger('click')
  await flushPromises()
  expect(document.querySelector('code')?.textContent).toBe(setup.secret)
  window.dispatchEvent(new Event('pagehide'))
  await nextTick()
  expect(document.body.textContent).not.toContain(setup.secret)
})
