import controlsCss from '../src/assets/styles/controls.css?raw'
import pagesCss from '../src/assets/styles/pages.css?raw'
import loginCss from '../src/modules/tenancy/styles/login.css?raw'
import tokensCss from '../src/assets/styles/tokens.css?raw'
import { Select as TSelect } from 'tdesign-vue-next'
import { KeyIcon } from 'tdesign-icons-vue-next'
import AdaptiveSelect from '../src/components/AdaptiveSelect'
import { selectOptions } from './controlQueries'
import inputCss from 'tdesign-vue-next/es/input/style/index.css?raw'
import selectCss from 'tdesign-vue-next/es/select/style/index.css?raw'
import { mockTransport } from './mockTransport'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory } from 'vue-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import AccountLoginPage from '../src/modules/tenancy/pages/AccountLoginPage.vue'
import {
  LOGIN_APPEARANCE_STORAGE_KEY,
  readLoginAppearance,
  saveLoginAppearance,
} from '../src/appearance/preferences'
import { defaultLocale, localeState, t } from '../src/modules/configuration/composables/localeStore'
import { createRoutes } from '../src/router'
import { setAccessToken, loadApiConfiguration } from '../src/utils/apiClient'

const envConfigText =
  'API_BASE_URL=/api\nPAGE_DEFAULT_SIZE=20\nPAGE_MAX_SIZE=100\nPAGE_SIZE_OPTIONS=10,20,50,100\nTENANT_SEARCH_SIZE=30\nWORKBENCH_RECENT_SIZE=5'

function jsonResponse(body: unknown, status = 200, headers: Record<string, string> = {}) {
  return Response.json(body, {
    status,
    headers,
  })
}

let branding: Record<string, unknown>
async function setupLogin(
  initialPath: string,
  handler: (url: string, init?: RequestInit) => Response | Promise<Response>,
  loadBranding = () => jsonResponse({ data: branding }),
  stubTransition = branding.captchaMode !== 'ALTCHA',
) {
  const fetchMock = vi.fn(async (input: string | URL | Request, init?: RequestInit) => {
    const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url
    if (url.includes('/config/.env')) return new Response(envConfigText)
    if (url.includes('/auth/tenant-branding')) return loadBranding()
    if (url.includes('/auth/providers') && !branding.code) return jsonResponse({data:{providers:[]}})
    return handler(url, init)
  })
  vi.stubGlobal('fetch', mockTransport(fetchMock))
  await loadApiConfiguration()

  const pinia = createPinia()
  const router = createRoutes(pinia, createMemoryHistory())
  await router.push(initialPath)
  await router.isReady()

  const wrapper = mount(AccountLoginPage, {
    global: { plugins: [pinia, router], stubs: { transition: stubTransition } },
    attachTo: document.body,
  })
  await flushPromises()
  return { wrapper, router, fetchMock }
}

describe('AccountLoginPage 登录页重写回归', () => {
  beforeEach(() => {
    branding = { matched: true, tenantId: '9007199254740993', title: 'Demo', name: 'ACME' }
    localStorage.removeItem(LOGIN_APPEARANCE_STORAGE_KEY)
    localeState.code = defaultLocale
    localeState.direction = 'ltr'
    localeState.texts = {}
  })

  it.each([false, true])('免选租户登录与找回密码均只使用账号，域名匹配 %s', async matched => {
    branding = { matched, title: 'Portal', tenantId: matched ? '9007199254740993' : '0' }
    const { wrapper, fetchMock } = await setupLogin('/login?tenantCode=other&tenantId=99', url =>
      url.endsWith('/auth/forgot') ? jsonResponse({ data: true }) : jsonResponse({ code:'LOGIN_FAILED' }, 401))
    try {
      expect(wrapper.find('#login-tenant').exists()).toBe(false)
      expect(wrapper.find('.login-form .t-select').exists()).toBe(false)
      expect(wrapper.get('.login-hero .brand-name').text()).toBe('Portal')
      expect(wrapper.get('.login-forgot').text()).toBe('忘记密码？')
      const account = 'employee-' + 'x'.repeat(60) + '@example.org'
      await wrapper.get('#login-username').setValue('  ' + account)
      await wrapper.get('#login-password').setValue('example')
      await wrapper.get('form').trigger('submit')
      await flushPromises()
      const post = fetchMock.mock.calls.find(([url]) => url === '/api/v1/auth/login')![1]!
      expect(JSON.parse(String(post.body))).toEqual({ account, password: 'example' })
      await wrapper.get('.login-forgot').trigger('click')
      await flushPromises()
      document.querySelector('form#forgot')!.dispatchEvent(new Event('submit', { bubbles:true, cancelable:true }))
      await flushPromises()
      const forgot = fetchMock.mock.calls.find(([url]) => url === '/api/v1/auth/forgot')![1]!
      expect(JSON.parse(String(forgot.body))).toEqual({ account })
      expect(document.body.textContent).toContain(t('wave.forgotDone'))
      expect(fetchMock.mock.calls.map(([url]) => String(url)).join(' ')).not.toMatch(/auth\/tenants|tenantCode=|tenantId=/)
    } finally { wrapper.unmount() }
  })

  it('首个必填账号聚焦，登录输入框与按钮等高并预留单行错误空间', async () => {
    branding = { matched: false, captchaMode:'ALTCHA' }
    const { wrapper } = await setupLogin('/login', () => jsonResponse({ data: [] }))
    const style = document.createElement('style')
    style.textContent = [controlsCss, pagesCss, inputCss, selectCss, loginCss].join('\n')
    document.head.append(style)
    try {
      const language = wrapper.get('.login-topbar').getComponent(AdaptiveSelect)
      expect(language.props('modelValue')).toBe(localeState.code)
      expect(getComputedStyle(language.element).inlineSize).toBe('128px')
      expect(wrapper.find('#login-tenant').exists()).toBe(false)
      for (const id of ['login-username','login-password']) {
        expect(getComputedStyle(wrapper.get('#' + id).element.closest('.t-input')!).height).toBe('42px')
      }
      expect(getComputedStyle(wrapper.get('.login-panel').element).justifyContent).toBe('center')
      expect(getComputedStyle(wrapper.get('.login-submit').element).height).toBe('42px')
      expect(getComputedStyle(wrapper.get('.login-fields').element).display).toBe('contents')
      expect(getComputedStyle(wrapper.get('#login-password').element.closest('.login-field')!).display).toBe('contents')
      const field = wrapper.get('#login-username').element.closest('.login-field')!
      const reserved = getComputedStyle(field).paddingBlockEnd
      expect(reserved).toBe('22px')
      await wrapper.get('.login-form').trigger('submit')
      expect(document.activeElement).toBe(wrapper.get('#login-username').element)
      expect(getComputedStyle(wrapper.get('#login-password-error').element).gridColumn).toBe('1')
      expect(getComputedStyle(wrapper.get('.login-forgot').element).gridColumn).toBe('2')
      const hint = getComputedStyle(wrapper.get('#login-username-error').element)
      expect(getComputedStyle(field).rowGap).toBe('2px')
      expect(hint.lineHeight).toBe('20px')
      expect(hint.overflowWrap).toBe('anywhere')
      expect(hint.whiteSpace).toBe('normal')
      expect(parseFloat(getComputedStyle(field).paddingBlockEnd) || 0).toBe(0)
      expect(parseFloat(getComputedStyle(field).rowGap) + parseFloat(hint.lineHeight) + (parseFloat(hint.marginBlockStart) || 0))
        .toBe(parseFloat(reserved))
      await wrapper.get('#login-username').setValue('chen')
      await vi.waitFor(() => expect(wrapper.find('#login-username-error').exists()).toBe(false))
      expect(getComputedStyle(field).paddingBlockEnd).toBe(reserved)
    } finally { wrapper.unmount(); style.remove() }
  })

  it('三档密度保持登录主按钮与验证码等高，报错原位替换提示槽',async()=>{
    branding = {...branding,captchaEnabled:true,captchaMode:'ARITHMETIC'}
    const {wrapper} = await setupLogin('/login',()=>jsonResponse({data:{
      mode:'ARITHMETIC',captchaId:'1',imageBase64:'data:image/gif;base64,YQ==',expiresIn:90,
    }}),undefined,false)
    const style=document.createElement('style')
    const root=document.documentElement
    const original=root.dataset.density
    style.textContent=[inputCss,controlsCss,pagesCss,tokensCss,loginCss].join('\n')
    document.head.append(style)
    try {
      const selector = (name:string) => getComputedStyle(wrapper.get(name).element)
      for(const [density,control,reserved] of [['COMPACT',38,18],['DEFAULT',42,22],['RELAXED',46,26]] as const) {
        root.dataset.density=density
        for (const element of wrapper.findAll('.login-fields .t-input, .login-submit')) {
          expect(getComputedStyle(element.element).height,density).toBe(control+'px')
        }
        expect(selector('.login-forgot').minBlockSize).toBe(reserved+'px')
        expect(selector('.captcha-row .t-input__suffix').flexBasis).toBe((control-2)*14/5+'px')
      }
      await wrapper.get('.login-form').trigger('submit')
      for(const density of ['COMPACT','DEFAULT','RELAXED']) {
        root.dataset.density=density
        const hint=selector('#captcha-error')
        expect(parseFloat(hint.paddingBlockStart)+parseFloat(hint.lineHeight)).toBe(parseFloat(selector('.login-forgot').minBlockSize))
      }
    } finally {
      if(original == null) delete root.dataset.density
      else root.dataset.density=original
      wrapper.unmount()
      style.remove()
    }
  })

  it.each(['ANIMATED','ARITHMETIC'])('空表提交时 %s 验证码与账号密码同时标红，单行报错原位替换预留空间', async mode => {
    branding = { ...branding, captchaEnabled:true, captchaMode:mode }
    const { wrapper } = await setupLogin('/login', () => jsonResponse({
      data:{ mode, captchaId:'1', imageBase64:'data:image/gif;base64,YQ==', expiresIn:90 },
    }), undefined, false)
    const style = document.createElement('style')
    style.textContent = [controlsCss, pagesCss, inputCss, loginCss, '.login-form { --td-error-color:#ac1b34 }'].join('\n')
    document.head.append(style)
    try {
      const inputs = ['username','password','captcha'].map(key => wrapper.get('#login-' + key))
      const fields = inputs.map(input => input.element.closest('.login-field')!)
      // 最后一个输入框、左侧错误提示和右侧找回链接直接参与表单网格。
      const forgot = wrapper.get('.login-forgot')
      expect(forgot.findComponent(KeyIcon).exists()).toBe(true)
      expect(getComputedStyle(wrapper.get('.login-form').element).gridTemplateColumns).toMatch(/^minmax\(0(?:px)?, 1fr\) auto$/)
      expect(getComputedStyle(fields[2]).display).toBe('contents')
      expect(getComputedStyle(fields[2].firstElementChild!).gridColumn).toBe('1 / -1')
      expect(getComputedStyle(wrapper.get('.login-submit').element).gridColumn).toBe('1 / -1')
      const recovery = () => getComputedStyle(forgot.element)
      expect(recovery().gridColumn).toBe('2')
      expect(recovery().height).toBe('auto')
      const reserved = fields.slice(0,2).map(field => parseFloat(getComputedStyle(field).paddingBlockEnd))
      reserved.push(parseFloat(recovery().minBlockSize))
      expect(reserved).toEqual([22,22,22])
      await wrapper.get('.login-form').trigger('submit')
      for (const [i,field] of fields.entries()) {
        expect(field.classList.contains('has-error')).toBe(true)
        expect(getComputedStyle(field.querySelector('.t-input')!).borderTopColor).toBe('rgb(172, 27, 52)')
        expect(inputs[i].attributes('aria-invalid')).toBe('true')
        const hint = field.querySelector('.field-error')!
        expect(hint.id).toBe(inputs[i].attributes('aria-describedby'))
        expect(hint.textContent?.trim()).toBeTruthy()
        const box = getComputedStyle(field)
        const message = getComputedStyle(hint)
        if (i === 2) {
          expect(message.gridColumn).toBe('1')
          expect(message.overflowWrap).toBe('anywhere')
          expect(message.whiteSpace).toBe('normal')
          expect(parseFloat(message.paddingBlockStart) + parseFloat(message.lineHeight)).toBe(reserved[i])
          expect(parseFloat(recovery().minBlockSize)).toBe(reserved[i])
        } else {
          expect((parseFloat(box.paddingBlockEnd) || 0) + parseFloat(box.rowGap) + parseFloat(message.lineHeight))
            .toBe(reserved[i])
        }
      }
      await inputs[2].setValue('4321')
      expect(fields.map(field => field.classList.contains('has-error'))).toEqual([true,true,false])
      await vi.waitFor(() => expect(wrapper.find('#captcha-error').exists()).toBe(false))
      expect(parseFloat(recovery().minBlockSize)).toBe(reserved[2])
    } finally { wrapper.unmount(); style.remove() }
  })

  it('目录服务来自选项插槽，切换认证源时同步清除旧密码', async () => {
    branding.code = 'demo'
    const providers = ['华东目录','华北目录'].map((name,i) => ({ id: String(i + 1), name, providerType: 'LDAP' }))
    const { wrapper } = await setupLogin('/login', () => jsonResponse({data:{providers}}))
    try {
      await wrapper.findAll('.login-method button')[1].trigger('click')
      const directory = wrapper.get('.login-form').getComponent(AdaptiveSelect)
      expect(selectOptions(directory).map(item=>item.label)).toEqual(['华东目录','华北目录'])
      await wrapper.get('#login-password').setValue('sample')
      directory.getComponent(TSelect).vm.$emit('change', '2')
      await flushPromises()
      expect(directory.props('modelValue')).toBe('2')
      expect(wrapper.get<HTMLInputElement>('#login-password').element.value).toBe('')
    } finally { wrapper.unmount() }
  })

  it('品牌、认证源和验证码均按当前域名加载，忽略地址中的租户参数', async () => {
    branding = { ...branding, code:'demo', captchaEnabled:true, matched:false }
    const { wrapper, fetchMock } = await setupLogin('/login?tenantCode=demo', url => url.includes('/auth/providers')
      ? jsonResponse({ data:{ providers:[] } })
      : jsonResponse({ data:{ captchaId:'one', imageBase64:'data:image/png;base64,YQ==', expiresIn:60 } }))
    for (const path of ['/auth/providers', '/auth/tenant-branding', '/auth/captcha']) {
      const calls = fetchMock.mock.calls.filter(([url]) => String(url).includes(path))
      expect(calls.map(([url]) => url)).toEqual(['/api/v1' + path])
    }
    wrapper.unmount()
  })
  it('loads providers only once while issuing the tenant captcha',async()=>{
    branding.code='demo'
    branding.captchaEnabled=true
    const {wrapper,fetchMock}=await setupLogin('/login',url=>url.includes('/auth/providers')
      ? jsonResponse({data:{providers:[]}})
      : jsonResponse({data:{captchaId:'one',imageBase64:'data:image/png;base64,YQ==',expiresIn:60}}))
    expect(fetchMock.mock.calls.filter(([url])=>String(url).includes('/auth/providers'))).toHaveLength(1)
    wrapper.unmount()
  })
  it('discovers tenant providers, submits directory credentials and shows provider marks',async()=>{
    branding.code='demo'
    const calls:string[]=[]
    const {wrapper}=await setupLogin('/login',(url,init)=>{
      if (url.includes('/auth/providers')) return jsonResponse({data:{providers:[
        {id:'2',providerType:'LDAP',name:'Directory'},{id:'3',providerType:'OIDC',name:'Company SSO'},
      ]}})
      if (init?.body) calls.push(String(init.body))
      return jsonResponse({code:'INVALID_ARGUMENT'},400)
    })
    expect(wrapper.text()).toContain('Company SSO')
    expect(wrapper.get('.login-intro .brand-name').text()).toBe('Demo')
    expect(wrapper.get('.login-heading h2').text()).toBe('账号登录')
    expect(wrapper.get('.other-title').text()).toBe('或使用账号密码登录')
    expect(wrapper.find('[data-provider=OIDC]').exists()).toBe(true)
    expect(wrapper.text()).not.toContain('注册账号')
    await wrapper.findAll('.login-method button')[1].trigger('click')
    await wrapper.get('#login-username').setValue('employee')
    await wrapper.get('#login-password').setValue('example')
    await wrapper.get('.login-form').trigger('submit')
    await flushPromises()
    expect(JSON.parse(calls[0])).toEqual({account:'employee',password:'example',providerId:'2'})
    wrapper.unmount()
  })
  afterEach(() => {
    setAccessToken('')
    vi.unstubAllGlobals()
    localStorage.removeItem(LOGIN_APPEARANCE_STORAGE_KEY)
    document.body.innerHTML = ''
  })

  it('sends only the external challenge response and resets it on failure', async () => {
    branding = { ...branding, captchaEnabled:true, captchaMode:'TURNSTILE', siteKey:'public-test-key' }
    const render = vi.fn((_el:HTMLElement,_opts:Record<string,(v:string)=>void>) => 'widget')
    const remove = vi.fn()
    vi.stubGlobal('turnstile',{render,remove})
    const {wrapper,fetchMock} = await setupLogin('/login',()=>jsonResponse({code:'CAPTCHA_INVALID'},400))
    expect(render).toHaveBeenCalledOnce()
    await wrapper.get('#login-username').setValue('test')
    await wrapper.get('#login-password').setValue('sample')
    await wrapper.get('form').trigger('submit')
    expect(fetchMock.mock.calls.some(([url])=>String(url).endsWith('/auth/login'))).toBe(false)
    render.mock.calls[0][1].callback('answer')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    const call = fetchMock.mock.calls.find(([url])=>String(url).endsWith('/auth/login'))
    expect(JSON.parse(String(call?.[1]?.body))).toEqual({account:'test',password:'sample',challengeResponse:'answer'})
    expect(fetchMock.mock.calls.some(([url])=>String(url).endsWith('/auth/captcha'))).toBe(false)
    expect(render).toHaveBeenCalledTimes(2)
    expect(remove).toHaveBeenCalledWith('widget')
    wrapper.unmount()
  })

  it('忘记密码空账号就地报错并聚焦，不弹浏览器提示且不提交请求', async () => {
    const { wrapper, fetchMock } = await setupLogin('/login', () => jsonResponse({data:true}))
    try {
      await wrapper.get('.login-forgot').trigger('click')
      await flushPromises()
      const form = document.querySelector<HTMLFormElement>('form#forgot')!
      expect(form.noValidate).toBe(true)
      form.dispatchEvent(new Event('submit', { bubbles:true, cancelable:true }))
      await flushPromises()
      expect(form.querySelector('#recover-error.field-error')?.textContent?.trim()).toBe(t('identity.login.enterUsername'))
      expect(document.activeElement).toBe(form.querySelector('input'))
      expect(fetchMock.mock.calls.some(([url]) => String(url).endsWith('/auth/forgot'))).toBe(false)
    } finally { wrapper.unmount() }
  })

  it('requests a recovery email for the matched tenant without sending the password',async () => {
    const {wrapper,fetchMock}=await setupLogin('/login',()=>jsonResponse({data:true}))
    await wrapper.get('#login-username').setValue('employee')
    await wrapper.get('#login-password').setValue('example')
    expect(wrapper.get('.login-forgot').text()).toBe('忘记密码？')
    expect(wrapper.get('.login-forgot').element.nextElementSibling).toBe(wrapper.get('.login-submit').element)
    await wrapper.get('.login-forgot').trigger('click')
    await flushPromises()
    const form = document.querySelector('form#forgot')!
    form.dispatchEvent(new Event('submit',{bubbles:true,cancelable:true}))
    await flushPromises()
    const call = fetchMock.mock.calls.find(([url])=>String(url).endsWith('/auth/forgot'))
    expect(JSON.parse(String(call?.[1]?.body))).toEqual({account:'employee'})
    expect(document.body.textContent).toContain(t('wave.forgotDone'))
    wrapper.unmount()
  })

  it('shows recovery on the unified entry even when the challenge is unavailable',async () => {
    branding={...branding,matched:false,tenantId:'0',code:'',captchaEnabled:true,captchaMode:'TURNSTILE'}
    const {wrapper}=await setupLogin('/login',()=>jsonResponse({}))
    expect(wrapper.text()).toContain('忘记密码')
    expect(wrapper.text()).toContain('外部验证暂不可用')
    wrapper.unmount()
  })

  it.each([
    ['空 502', () => new Response(null, { status: 502 }), '无法连接服务器，请稍后重试', 'Unable to connect to the server. Please try again later.'],
    ['连接失败', () => { throw new TypeError('Failed to fetch') }, '无法连接服务器，请稍后重试', 'Unable to connect to the server. Please try again later.'],
    ['超时', () => { throw new DOMException('', 'TimeoutError') }, '服务器响应超时，请稍后重试', 'The server took too long to respond. Please try again later.'],
    ['内部错误', () => jsonResponse({ message: 'Internal Server Error' }, 500), '服务器内部错误，请联系管理员', 'Internal server error. Please contact your administrator.'],
    ['业务译文', () => jsonResponse({ code: 'INVALID_ARGUMENT', message: '请核对租户' }, 400, { 'Content-Language': 'zh-CN' }),
      '请核对租户', 'One or more fields are invalid. Check your input.'],
  ] as const)('初始化%s后双向切换语言不请求，手动重试恢复', async (_, fail, zh, en) => {
    let calls = 0
    const { wrapper, fetchMock } = await setupLogin('/login', () => jsonResponse({}), () =>
      ++calls === 1 ? fail() : jsonResponse({ data: branding }))
    const before = fetchMock.mock.calls.length
    const language = wrapper.getComponent(AdaptiveSelect)
    for (const [code, message, button] of [['zh-CN', zh, '重试'], ['en-US', en, 'Retry'], ['zh-CN', zh, '重试']]) {
      language.vm.$emit('change', code)
      await flushPromises()
      expect(language.props('modelValue')).toBe(code)
      expect(wrapper.get('.login-alert').text()).toBe(message)
      expect(wrapper.get('.login-submit').text()).toBe(button)
      expect(fetchMock).toHaveBeenCalledTimes(before)
    }
    expect(calls).toBe(1)
    await wrapper.get('.login-submit').trigger('click')
    await flushPromises()
    expect(calls).toBe(2)
    expect(wrapper.find('.login-alert').exists()).toBe(false)
    expect(wrapper.get('h1').text()).toBe('Demo')
    wrapper.unmount()
  })

  it('验证码失败原因和登录失败提示跟随语言切换，登录失败自动换图', async () => {
    branding.captchaEnabled = true
    let count = 0
    const { wrapper, fetchMock } = await setupLogin('/login', url => url.endsWith('/auth/captcha')
      ? ++count === 1 ? new Response('<html>proxy</html>', { status: 503 })
        : jsonResponse({ data: { captchaId: String(count), imageBase64: 'data:image/png;base64,YQ==', expiresIn: 60 } })
      : jsonResponse({ code: 'LOGIN_FAILED', message: '请核对账号' }, 401, { 'Content-Language': 'zh-CN' }))
    expect(wrapper.get('#captcha-error').text()).toBe('验证码加载失败 · 无法连接服务器，请稍后重试')
    localeState.code = 'en-US'
    await flushPromises()
    expect(wrapper.get('#captcha-error').text()).toContain('Unable to connect to the server.')
    localeState.code = 'zh-CN'
    await wrapper.get('.captcha-image-btn').trigger('click')
    await flushPromises()
    await wrapper.get('#login-username').setValue('sample')
    await wrapper.get('#login-password').setValue('sample')
    await wrapper.get('#login-captcha').setValue('ABCD')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(count).toBe(3)
    const calls = fetchMock.mock.calls.length
    expect(wrapper.get('.login-alert').text()).toBe('请核对账号')
    localeState.code = 'en-US'
    await flushPromises()
    expect(wrapper.get('.login-alert').text()).toBe('The account or password is incorrect.')
    expect(fetchMock).toHaveBeenCalledTimes(calls)
    wrapper.unmount()
  })

  it('shows attempts left and counts down account lock time even for HTTP 423', async () => {
    vi.useFakeTimers()
    try {
      let locked = false
      const { wrapper } = await setupLogin('/login', url => !url.endsWith('/auth/login')
        ? jsonResponse({ code: 'AUTH_REQUIRED' }, 401)
        : locked ? jsonResponse({ code:'ACCOUNT_LOCKED', message:'登录已锁定，请在 2 秒后重试。', details:{ retryAfter:2 } },423, { 'Content-Language':'zh-CN' })
          : jsonResponse({ code:'LOGIN_FAILED', details:{ remainingAttempts:4 } },401))
      await wrapper.get('#login-username').setValue('sample')
      await wrapper.get('#login-password').setValue('sample')
      await wrapper.get('form.login-form').trigger('submit')
      await flushPromises()
      expect(wrapper.get('.login-alert').text()).toContain('4')
      locked = true
      await wrapper.get('#login-password').setValue('sample')
      await wrapper.get('form.login-form').trigger('submit')
      await flushPromises()
      expect(wrapper.get('.login-alert').text()).toBe('登录已锁定，请在 2 秒后重试。')
      localeState.code = 'en-US'
      await vi.advanceTimersByTimeAsync(1000)
      expect(wrapper.get('.login-alert').text()).toBe('Account locked. Try again in 1 seconds.')
      localeState.code = 'zh-CN'
      await flushPromises()
      expect(wrapper.get('.login-alert').text()).toBe('登录已锁定，请在 1 秒后重试。')
      await vi.advanceTimersByTimeAsync(1000)
      expect(wrapper.find('.login-alert').exists()).toBe(false)
      wrapper.unmount()
    } finally { vi.useRealTimers() }
  })

  it.each([
    ['/login', { code:'LOGIN_WAIT', details: { retryAfter: 3 } }, ''],
    ['/login', { details: { retryAfter: 3 } }, '10'],
    ['/login', { retryAfter: '3' }, ''],
    ['/login', {}, '3'],
  ] as const)('%s 登录限流按剩余秒数递减、归零撤下提示并停止计时 %j', async (path, body, header) => {
    vi.useFakeTimers()
    try {
      const { wrapper } = await setupLogin(path, url => url.endsWith('/auth/login')
        ? jsonResponse({ code: 'TOO_MANY_ATTEMPTS', ...body }, 429, { 'Retry-After': header })
        : jsonResponse({ code: 'AUTH_REQUIRED' }, 401))
      await wrapper.get('#login-username').setValue('sample')
      await wrapper.get('#login-password').setValue('sample')
      const cleared = vi.spyOn(window, 'clearInterval')
      await wrapper.get('form.login-form').trigger('submit')
      await flushPromises()
      const alert = () => wrapper.get('.login-form .login-alert').text()
      expect(alert()).toContain('3 秒后重试')
      await vi.advanceTimersByTimeAsync(1000)
      expect(alert()).toContain('2 秒后重试')
      localeState.code = 'en-US'
      localeState.texts = { 'identity.login.retryAfterSuffix': ', retry in {seconds}s' }
      await vi.advanceTimersByTimeAsync(1000)
      expect(alert()).toContain('retry in 1s')
      await vi.advanceTimersByTimeAsync(1000)
      expect(wrapper.find('.login-alert').exists()).toBe(false)
      expect(cleared).toHaveBeenCalled()
      wrapper.unmount()
    } finally {
      vi.restoreAllMocks()
      vi.useRealTimers()
    }
  })

  it('休眠恢复按截止时间校准，重新提交和卸载均释放倒计时', async () => {
    vi.useFakeTimers()
    try {
      const { wrapper } = await setupLogin('/login', url => url.endsWith('/auth/login')
        ? jsonResponse({ code: 'RATE_LIMIT_EXCEEDED' }, 429, { 'Retry-After': '290' })
        : jsonResponse({ code: 'AUTH_REQUIRED' }, 401))
      const cleared = vi.spyOn(window, 'clearInterval')
      const started = vi.spyOn(window, 'setInterval')
      const submit = async () => {
        await wrapper.get('#login-username').setValue('sample')
        await wrapper.get('#login-password').setValue('sample')
        await wrapper.get('form.login-form').trigger('submit')
        await flushPromises()
        expect(wrapper.get('.login-alert').text()).toContain('290 秒后重试')
        return started.mock.results.at(-1)?.value
      }
      const first = await submit()
      vi.setSystemTime(Date.now() + 287250)
      document.dispatchEvent(new Event('visibilitychange'))
      await flushPromises()
      expect(wrapper.get('.login-alert').text()).toContain('3 秒后重试')
      const second = await submit()
      expect(cleared).toHaveBeenCalledWith(first)
      await vi.advanceTimersByTimeAsync(3000)
      expect(wrapper.get('.login-alert').text()).toContain('287 秒后重试')
      const third = await submit()
      expect(cleared).toHaveBeenCalledWith(second)
      wrapper.unmount()
      expect(cleared).toHaveBeenCalledWith(third)
    } finally {
      vi.restoreAllMocks()
      vi.useRealTimers()
    }
  })
  it('七组主题色与浅深模式独立切换并持久化，异常值回退朱砂绛红浅色', async () => {
    // 验证损坏或不可用 localStorage 安全回退默认值
    expect(readLoginAppearance({ getItem: () => '{broken json' })).toEqual({ theme: 'red', mode: 'light' })
    expect(readLoginAppearance({ getItem: () => '{"theme":"unknown","mode":"neon"}' })).toEqual({
      theme: 'red',
      mode: 'light',
    })
    expect(
      readLoginAppearance({
        getItem: () => {
          throw new Error('storage blocked')
        },
      }),
    ).toEqual({ theme: 'red', mode: 'light' })
    expect(() =>
      saveLoginAppearance(
        { theme: 'celadon', mode: 'dark' },
        {
          setItem: () => {
            throw new Error('quota exceeded')
          },
        },
      ),
    ).not.toThrow()

    const { wrapper } = await setupLogin('/login', (url) => {
      if (url.endsWith('/auth/me')) return jsonResponse({ code: 'AUTH_REQUIRED', message: '请重新登录' }, 401)
      return jsonResponse({ data: {} })
    })

    const root = wrapper.get('.login-screen')
    expect(root.attributes('data-theme')).toBe('red')
    expect(document.documentElement.getAttribute('theme-mode')).toBe('light')
    expect(wrapper.find('.login-topbar .brand').exists()).toBe(false)
    expect(wrapper.findAll('.login-screen .brand')).toHaveLength(1)
    expect(wrapper.get('.login-stage .login-intro h1 .brand-name').text()).toBe(branding.title)
    expect(wrapper.find('.login-intro .brand-mark').exists()).toBe(true)
    expect(loginCss).toMatch(/\.login-hero \.brand \{[^}]*font-size: 22px; font-weight: 600; line-height: 32px;/)
    expect(loginCss).toContain('.login-side { align-items: flex-start; padding-block-start: clamp(48px, 10vh, 112px); }')
    expect(loginCss).not.toMatch(/\.(?:login-stage|login-intro|login-panel) \{[^}]*(?:^|[;\s])(?:min-|max-)?(?:height|block-size):/m)
    expect(loginCss).toMatch(/\.login-hero \.brand-mark \{ inline-size: 28px; block-size: 28px;/)
    expect(loginCss).toMatch(/\.login-intro-copy p \{[^}]*font-size: 14px;/)
    expect(loginCss).toMatch(/\.login-intro \{[^}]*flex-direction: column;[^}]*justify-content: flex-start;[^}]*gap: 24px;/)
    expect(loginCss).toMatch(/\.login-panel \{[^}]*border-inline-start: 1px solid/)
    expect(loginCss).toMatch(/\.login-illustration \{[^}]*width: 100%; max-width: 400px;/)
    expect(loginCss).toMatch(/\.login-artwork \{[^}]*flex: 1; display: flex; align-items: center; justify-content: center;/)
    expect(loginCss).toMatch(/\.login-panel \{[^}]*justify-content: center;[^}]*padding: 44px 40px;/)
    expect(loginCss).toMatch(/@media \(max-width: 800px\)[\s\S]*?\.login-panel \{[^}]*justify-content: flex-start;/)
    expect(loginCss).toMatch(/\.login-intro \{[^}]*padding: 44px 32px;/)
    expect(loginCss).toMatch(/\.login-artwork \{[^}]*aspect-ratio: 1;/)
    expect(wrapper.find('.login-topbar .login-utilities').exists()).toBe(true)
    expect(wrapper.find('.login-scenery').exists()).toBe(false)
    expect(loginCss).not.toMatch(/(?:radial|linear)-gradient\(/)
    for (const surface of ['.login-screen', '.login-intro']) {
      const rule = loginCss.slice(loginCss.indexOf(surface + ' {')).split('}')[0]
      expect(rule).toContain('background: var(--lx-surface)')
    }
    expect(wrapper.get('.login-stage > .login-intro .login-artwork').attributes('aria-hidden')).toBe('true')
    expect(wrapper.find('.login-stage > .login-panel .login-form').exists()).toBe(true)
    expect(loginCss).toMatch(/\.login-stage\s*\{[^}]*max-width: 820px;[^}]*grid-template-columns:\s*minmax\(0, 46fr\) minmax\(0, 54fr\)/)
    expect(loginCss).toMatch(/@media \(max-width: 800px\)[\s\S]*?\.login-intro-copy p, \.login-artwork\s*\{[^}]*display:\s*none/)
    expect(loginCss).not.toMatch(/\.login-intro\s*\{[^}]*display:\s*none/)
    expect(loginCss).toMatch(/\.login-form \.login-submit\s*\{[^}]*height: var\(--login-control-size\); width: 100%; border-radius: 999px/)
    expect(loginCss).toContain('--login-message-inset: calc(var(--field-space) - var(--field-message))')
    expect(loginCss).toMatch(/\.login-heading h2 \{[^}]*border-block-end: 2px solid var\(--td-brand-color\)/)
    expect(wrapper.find('.login-welcome, .login-subtitle').exists()).toBe(false)
    expect(wrapper.find('label[for="login-username"],label[for="login-password"]').exists()).toBe(false)
    expect(wrapper.get('#login-username').attributes('placeholder')).toBe(t('identity.login.username'))
    expect(wrapper.get('#login-password').attributes('placeholder')).toBe(t('identity.login.enterPassword'))
    for (const name of ['username','password']) {
      const input = wrapper.get('#login-' + name)
      expect(input.attributes('aria-label')).toBe(t('identity.login.' + name))
      expect(input.element.closest('.t-input')!.querySelector('.t-input__prefix')).toBeTruthy()
    }
    const art = wrapper.get('.login-illustration')
    expect(art.attributes('viewBox')).toBe('36 32 348 252')
    expect(art.findAll('g[filter]')).toHaveLength(3)
    expect(art.get('linearGradient stop').attributes('stop-color')).toBe('var(--td-brand-color)')
    expect(art.get('g rect').attributes('fill')).toBe('var(--lx-surface)')
    expect(art.get('path[stroke-width="3"]').attributes('stroke')).toBe('var(--decorative-white)')
    expect(art.get('circle[r="5"]').attributes('fill')).toBe('var(--decorative-white)')
    expect(loginCss).toContain('.login-screen[data-mode=dark] .login-illustration')
    expect(loginCss).toContain('prefers-reduced-motion:no-preference')
    expect(loginCss).toContain(':root:not(.motion-off) .login-stage')
    expect(root.attributes('data-mode')).toBe('light')

    await wrapper.get('.theme-trigger').trigger('click')
    await flushPromises()
    document.querySelector<HTMLButtonElement>('.theme-choice[aria-pressed="true"]')!.click()
    await flushPromises()
    expect(readLoginAppearance()).toEqual({theme:'red',mode:'light'})

    await wrapper.get('.theme-trigger').trigger('click')
    await flushPromises()
    const choices = Array.from(document.querySelectorAll<HTMLButtonElement>('.theme-choice'))
    expect(choices.map((option) => option.textContent?.trim())).toEqual([
      '朱砂绛红', '琥珀松烟', '银杏金黄', '松林翠绿', '青瓷黛绿', '晴空浅蓝', '藤萝绛紫',
    ])
    choices[4].click()
    await flushPromises()
    expect(root.attributes('data-theme')).toBe('celadon')
    expect(root.attributes('data-mode')).toBe('light')
    for (const suffix of ['', '-hover', '-active']) {
      expect(document.documentElement.style.getPropertyValue('--lx-accent-ink' + suffix)).toBe('#ffffff')
    }

    await wrapper.get('.mode-trigger').trigger('click')
    expect(root.attributes('data-theme')).toBe('celadon')
    expect(root.attributes('data-mode')).toBe('dark')
    expect(document.documentElement.getAttribute('theme-mode')).toBe('dark')
    expect(JSON.parse(localStorage.getItem(LOGIN_APPEARANCE_STORAGE_KEY) || '{}')).toEqual({
      theme: 'celadon',
      mode: 'dark',
    })

    wrapper.unmount()

    // 重新挂载恢复已存偏好
    const restored = await setupLogin('/login', (url) => {
      if (url.endsWith('/auth/me')) return jsonResponse({ code: 'AUTH_REQUIRED', message: '请重新登录' }, 401)
      return jsonResponse({ data: {} })
    })
    expect(restored.wrapper.get('.login-screen').attributes('data-theme')).toBe('celadon')
    expect(restored.wrapper.get('.login-screen').attributes('data-mode')).toBe('dark')
    restored.wrapper.unmount()
  })

  it.each(['ANIMATED','ARITHMETIC'])('renders and refreshes the %s GIF with the tenant background',async mode=>{
    branding = {...branding,captchaEnabled:true,captchaMode:mode,loginBackground:'/api/v1/site-settings/login-background/1-2'}
    let count=0
    const images=['data:image/gif;base64,YQ==','data:image/gif;base64,Yg==']
    const {wrapper}=await setupLogin('/login',()=>{
      count++
      return jsonResponse({data:{mode,captchaId:String(count),imageBase64:images[count-1],expiresIn:90}})
    })
    expect(wrapper.get('.login-scenery img').attributes('src')).toBe(branding.loginBackground)
    expect(wrapper.find('.login-scenery svg').exists()).toBe(false)
    const code = wrapper.get('#login-captcha')
    expect(code.attributes('aria-label')).toBe(t('identity.login.captcha'))
    expect(wrapper.find('label[for="login-captcha"]').exists()).toBe(false)
    const suffix = wrapper.get('.captcha-row .t-input__suffix')
    expect(suffix.element.closest('.t-input')).toBe(code.element.closest('.t-input'))
    expect(suffix.get('.captcha-image-btn .t-button__text img').attributes('src')).toBe(images[0])
    expect(suffix.get('.captcha-image-btn').attributes('title')).toContain(suffix.get('#captcha-time').text())
    expect(loginCss).toMatch(/\.captcha-row \.t-input \{ padding-inline-end: 0; overflow: hidden;/)
    expect(loginCss).toMatch(/\.captcha-row \.t-input__suffix \{[^}]*flex: 0 0 calc\(var\(--login-input-content\) \* 14 \/ 5\); height: 100%;/)
    expect(loginCss).toMatch(/\.captcha-row \.captcha-image-btn\.t-button \{[^}]*height: 100%; width: 100%;[^}]*border: 0; border-radius: 0;/)
    expect(loginCss).toMatch(/\.captcha-image-btn\.t-button:has\(img\) \{ background: #fff;/)
    expect(loginCss).toMatch(/\.captcha-image-btn \.t-button__text:has\(img\) \{ width: 100%; height: 100%;/)
    expect(loginCss).toMatch(/\.captcha-image-btn img \{[^}]*width: 100%; height: 100%; object-fit: fill;/)
    expect(wrapper.get('#login-captcha').attributes('disabled')).toBeUndefined()
    await wrapper.get('#login-captcha').setValue('7')
    await wrapper.get('.captcha-image-btn').trigger('click')
    await flushPromises()
    expect(count).toBe(2)
    expect(wrapper.get('.captcha-image-btn img').attributes('src')).toBe(images[1])
    expect(wrapper.get<HTMLInputElement>('#login-captcha').element.value).toBe('')
    await wrapper.get('.login-scenery img').trigger('error')
    expect(wrapper.find('.login-scenery img').exists()).toBe(false)
    expect(wrapper.find('.login-intro .login-illustration').exists()).toBe(true)
    expect(wrapper.get('.login-intro-copy .brand-name').text()).toBe(branding.title)
    wrapper.unmount()
  })
  it.each([
    ['ARITHMETIC','data:image/png;base64,YQ=='],
    ['ARITHMETIC','data:image/svg+xml;base64,YQ=='],
    ['ANIMATED','data:image/gif;base64,YQ=='],
  ])('rejects an incompatible arithmetic challenge (%s, %s)',async(mode,imageBase64)=>{
    branding = {...branding,captchaEnabled:true,captchaMode:'ARITHMETIC'}
    const {wrapper}=await setupLogin('/login',()=>jsonResponse({data:{mode,captchaId:'one',imageBase64,expiresIn:90}}))
    expect(wrapper.find('.captcha-image-btn img').exists()).toBe(false)
    expect(wrapper.get('#login-captcha').attributes('disabled')).toBeDefined()
    expect(wrapper.find('#captcha-error').exists()).toBe(true)
    wrapper.unmount()
  })
  function captchaData(captchaId:string) {
    return { captchaId, mode:'ALTCHA', expiresIn:60, challenge:{ signature:'signature-'+captchaId,
      parameters:{algorithm:'PBKDF2/SHA-256', nonce:'nn', salt:'ss', cost:5000, keyLength:32,
        keyPrefix:'pre', keySignature:'sig', expiresAt:Math.floor(Date.now()/1000)+30, data:{version:2}} } }
  }
  async function startVerification(wrapper:Awaited<ReturnType<typeof setupLogin>>['wrapper']) {
    await wrapper.get('#login-username').setValue('sample')
    await wrapper.get('#login-password').setValue('sample')
    await wrapper.get('form').trigger('submit')
    await vi.waitFor(()=>expect(document.querySelector('.verification-dialog altcha-widget')).toBeTruthy())
  }

  it('ALTCHA 仅传递原始挑战，失败换题，只提交一次性通行码',async()=>{
    branding={...branding,code:'demo',captchaEnabled:true,captchaMode:'ALTCHA'}
    const challenges:ReturnType<typeof captchaData>[]=[]
    const checks:unknown[]=[]
    const {wrapper,fetchMock}=await setupLogin('/login',(url,init)=>{
      if(url.includes('/auth/providers')) return jsonResponse({data:{providers:[]}})
      if(url.endsWith('/auth/captcha/verify')){
        checks.push(JSON.parse(String(init?.body)))
        return checks.length===1 ? jsonResponse({code:'CAPTCHA_INVALID'},400)
          : jsonResponse({data:{captchaId:'pass-id',captchaCode:'pass-code',expiresIn:45}})
      }
      if(url.endsWith('/auth/captcha')) {
        const data=captchaData(String(challenges.length+1))
        challenges.push(data)
        return jsonResponse({data})
      }
      return jsonResponse({code:'LOGIN_FAILED'},401)
    })
    try {
      await wrapper.get('form').trigger('submit')
      expect(challenges).toHaveLength(0)
      await startVerification(wrapper)
      const widget=()=>document.querySelector('altcha-widget')!
      expect(widget().getConfiguration().challenge).toEqual(challenges[0].challenge)
      expect(globalThis.$altcha.algorithms.has('PBKDF2/SHA-256')).toBe(true)
      const payload=btoa(JSON.stringify({challenge:challenges[0].challenge,solution:{}}))
      const verify=(element:Element)=>element.dispatchEvent(new CustomEvent('verified',{detail:{payload}}))
      const previous=widget()
      verify(previous)
      verify(previous)
      await flushPromises()
      expect(checks).toEqual([{captchaId:'1',payload}])
      expect(challenges).toHaveLength(2)
      expect(widget()).not.toBe(previous)
      expect(widget().getConfiguration().challenge).toEqual(challenges[1].challenge)
      verify(widget())
      await flushPromises()
      const posts=()=>fetchMock.mock.calls.filter(([url])=>url==='/api/v1/auth/login')
      expect(posts()).toHaveLength(1)
      expect(JSON.parse(String(posts()[0][1]?.body))).toEqual({account:'sample',password:'sample',
        captchaId:'pass-id',captchaCode:'pass-code'})
      expect(document.querySelector('.verification-dialog')).toBeNull()
      await startVerification(wrapper)
      expect(challenges).toHaveLength(3)
      document.querySelector<HTMLButtonElement>('.refresh-challenge')!.click()
      await flushPromises()
      expect(challenges).toHaveLength(4)
      document.querySelector<HTMLButtonElement>('.verification-dialog .t-dialog__close')!.click()
      await flushPromises()
      expect(posts()).toHaveLength(1)
    } finally { wrapper.unmount() }
  })
  it('ALTCHA 校验限流读取 RateLimit-Reset 倒计时，丢弃原挑战且不自动重试',async()=>{
    branding={matched:false,captchaEnabled:true,captchaMode:'ALTCHA'}
    let issued = 0
    const {wrapper, fetchMock} = await setupLogin('/login',url=>{
      if(url.endsWith('/auth/captcha')) return jsonResponse({data:captchaData(String(++issued))})
      if(url.endsWith('/auth/captcha/verify')) return jsonResponse({code:'TOO_MANY_REQUESTS'},429,{'RateLimit-Reset':'3'})
      return jsonResponse({code:'LOGIN_FAILED'},401)
    })
    try {
      await startVerification(wrapper)
      const widget = document.querySelector('altcha-widget')!
      widget.dispatchEvent(new CustomEvent('verified',{detail:{payload:'once'}}))
      await flushPromises()
      expect(wrapper.get('.login-alert').text()).toContain('3 秒后重试')
      expect(document.querySelector('.verification-dialog')).toBeNull()
      expect(issued).toBe(1)
      expect(fetchMock.mock.calls.some(([url])=>String(url).includes('/auth/login'))).toBe(false)
    } finally { wrapper.unmount() }
  })
  it('宿主 ALTCHA 使用 Unix 秒判断过期，旧挑战和关闭后的校验响应均作废',async()=>{
    branding={matched:false,captchaEnabled:true,captchaMode:'ALTCHA'}
    let issued=0
    let complete!:(r:Response)=>void
    const {wrapper,fetchMock}=await setupLogin('/login',url=>{
      if(url.endsWith('/auth/captcha')) return jsonResponse({data:captchaData(String(++issued))})
      if(url.endsWith('/auth/captcha/verify')) return new Promise<Response>(resolve=>{complete=resolve})
      return jsonResponse({code:'LOGIN_FAILED'},401)
    })
    try {
      await startVerification(wrapper)
      const previous=document.querySelector('altcha-widget')!
      const now=Date.now()
      const clock=vi.spyOn(Date,'now').mockReturnValue(now+31000)
      document.dispatchEvent(new Event('visibilitychange'))
      await flushPromises()
      clock.mockRestore()
      expect(issued).toBe(2)
      previous.dispatchEvent(new CustomEvent('verified',{detail:{payload:'old'}}))
      expect(complete).toBeUndefined()
      document.querySelector('altcha-widget')!.dispatchEvent(new CustomEvent('verified',{detail:{payload:'new'}}))
      await flushPromises()
      document.querySelector<HTMLButtonElement>('.verification-dialog .t-dialog__close')!.click()
      await flushPromises()
      complete(jsonResponse({data:{captchaId:'pass',captchaCode:'expired',expiresIn:10}}))
      await flushPromises()
      expect(fetchMock.mock.calls.some(([url])=>String(url).includes('/auth/login'))).toBe(false)
    } finally { wrapper.unmount() }
  })
  it('域名匹配的白标不提交租户 ID 或编码', async () => {
    branding = { ...branding, viceTitle: 'Custom subtitle', watermark: 'Internal watermark', copyright:'Copyright Demo', icp:'ICP 001', logo: '/brand.png' }
    const { wrapper, fetchMock } = await setupLogin('/login', () => jsonResponse({ code: 'INVALID_CREDENTIALS' }, 401))
    expect(wrapper.get('h1').text()).toBe('Demo')
    expect(wrapper.text()).toContain('Custom subtitle')
    expect(wrapper.get('.login-footer').text()).toBe('Copyright Demo · ICP 001')
    expect(wrapper.text()).not.toContain('Internal watermark')
    expect(wrapper.find('img[src="/brand.png"]').exists()).toBe(true)
    expect(wrapper.find('#login-tenant').exists()).toBe(false)
    await wrapper.get('form').trigger('submit')
    expect(wrapper.get('#login-username').attributes('aria-invalid')).toBe('true')
    await wrapper.get('#login-username').setValue('sample')
    await wrapper.get('#login-password').setValue('sample')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    const post = fetchMock.mock.calls.find(([url]) => url === '/api/v1/auth/login')![1]!
    expect(JSON.parse(String(post.body))).toEqual({ account: 'sample', password: 'sample' })
    expect(new Headers(post.headers).has('Authorization')).toBe(false)
    expect(wrapper.find('.login-alert').exists()).toBe(true)
    wrapper.unmount()
  })

  it('统一入口按配置加载验证码并携带挑战 ID', async () => {
    branding = { matched: false, captchaEnabled: true }
    const { wrapper, fetchMock } = await setupLogin('/login', url => url.endsWith('/auth/captcha')
      ? jsonResponse({ data: { captchaId: 'a', imageBase64: 'data:image/png;base64,YQ==', expiresIn: 60 } }) : jsonResponse({ code: 'INVALID_CREDENTIALS' }, 401))
    await wrapper.get('#login-username').setValue('sample')
    await wrapper.get('#login-password').setValue('example')
    await wrapper.get('form').trigger('submit')
    expect(wrapper.findAll('.field-error')).toHaveLength(1)
    await wrapper.get('#login-captcha').setValue('ABCD')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    const post = fetchMock.mock.calls.find(([url]) => url === '/api/v1/auth/login')![1]!
    expect(JSON.parse(String(post.body))).toEqual({ account:'sample', password:'example', captchaId: 'a', captchaCode: 'ABCD' })
    wrapper.unmount()
  })

  it('关闭图形验证码时不读取挑战，也不提交验证码字段', async () => {
    branding.captchaEnabled = false
    const { wrapper, fetchMock } = await setupLogin('/login', () => jsonResponse({ code: 'LOGIN_FAILED' }, 401))
    expect(wrapper.find('#login-captcha').exists()).toBe(false)
    await wrapper.get('#login-username').setValue('sample')
    await wrapper.get('#login-password').setValue('example')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(fetchMock.mock.calls.filter(([url]) => String(url).includes('/captcha'))).toHaveLength(0)
    const post = fetchMock.mock.calls.find(([url]) => url === '/api/v1/auth/login')![1]!
    expect(Object.keys(JSON.parse(String(post.body))).sort()).toEqual(['account','password'])
    wrapper.unmount()
  })

  it('验证码签发失败后可手动重试，成功后显示服务端 PNG', async () => {
    branding.captchaEnabled = true
    const imageBase64 = 'data:image/png;base64,YQ=='
    let count = 0
    const { wrapper, fetchMock } = await setupLogin('/login', () => ++count === 1
      ? jsonResponse({ code:'RATE_LIMITED' }, 429)
      : jsonResponse({ data:{ captchaId:'retry', imageBase64, expiresIn:120 } }))
    expect(wrapper.find('#captcha-error').exists()).toBe(true)
    expect(wrapper.get('#login-captcha').attributes('disabled')).toBeDefined()
    await wrapper.get('.captcha-image-btn').trigger('click')
    await flushPromises()
    expect(wrapper.find('#captcha-error').exists()).toBe(false)
    const trigger = wrapper.get('.captcha-image-btn')
    expect(trigger.attributes('aria-label')).toBeTruthy()
    expect(trigger.attributes('type')).toBe('button')
    expect(trigger.get('img').attributes()).toMatchObject({src:imageBase64, width:'140', height:'50'})
    await trigger.get('img').trigger('error')
    expect(wrapper.find('#captcha-error').exists()).toBe(true)
    expect(trigger.find('img').exists()).toBe(false)
    expect(fetchMock.mock.calls.filter(([url]) => url === '/api/v1/auth/captcha')).toHaveLength(2)
    wrapper.unmount()
  })

  it('按过期时间倒计时，休眠后过期清空输入，换图后重计，卸载后停止', async () => {
    vi.useFakeTimers()
    try {
      branding.captchaEnabled = true
      let count = 0
      const { wrapper } = await setupLogin('/login', () => jsonResponse({ data: {
        captchaId: String(++count), expiresIn: 3, imageBase64: count === 1 ? 'data:image/png;base64,YQ==' : 'data:image/png;base64,Yg==',
      } }))
      const image = () => wrapper.get('.captcha-image-btn img').attributes('src')
      expect(image()).toBe('data:image/png;base64,YQ==')
      expect(wrapper.get('#captcha-time').text()).toContain('3')
      await vi.advanceTimersByTimeAsync(1000)
      expect(wrapper.get('#captcha-time').text()).toContain('2')
      await wrapper.get('#login-captcha').setValue('ABCD')
      await wrapper.get('.captcha-image-btn').trigger('click')
      await flushPromises()
      expect(image()).toBe('data:image/png;base64,Yg==')
      expect(wrapper.get('#captcha-time').text()).toContain('3')
      expect((wrapper.get('#login-captcha').element as HTMLInputElement).value).toBe('')
      await wrapper.get('#login-captcha').setValue('ABCD')
      vi.setSystemTime(Date.now() + 5000)
      document.dispatchEvent(new Event('visibilitychange'))
      await flushPromises()
      expect(wrapper.find('#captcha-time').exists()).toBe(false)
      expect(wrapper.get('#captcha-error').text()).toContain('过期')
      expect((wrapper.get('#login-captcha').element as HTMLInputElement).value).toBe('')
      expect(count).toBe(2)
      await wrapper.get('.captcha-image-btn').trigger('click')
      await flushPromises()
      expect(count).toBe(3)
      const cleared = vi.spyOn(window, 'clearInterval')
      wrapper.unmount()
      expect(cleared).toHaveBeenCalled()
      cleared.mockRestore()
    } finally { vi.useRealTimers() }
  })

  it.each(['CAPTCHA_INVALID', 'CAPTCHA_EXPIRED', 'LOGIN_FAILED'])('%s 后自动换图，重试使用新挑战和新输入', async code => {
    branding.captchaEnabled = true
    let count = 0
    const { wrapper, fetchMock } = await setupLogin('/login', url => url.endsWith('/auth/captcha')
      ? jsonResponse({ data: { captchaId: String(++count), imageBase64: 'data:image/png;base64,YQ==', expiresIn: 30 } })
      : jsonResponse({ code }, code === 'LOGIN_FAILED' ? 401 : 400))
    await wrapper.get('#login-username').setValue('sample')
    await wrapper.get('#login-password').setValue('example')
    for (const value of ['ABCD','BCDE']) {
      await wrapper.get('#login-captcha').setValue(value)
      await wrapper.get('form').trigger('submit')
      await flushPromises()
      expect((wrapper.get('#login-captcha').element as HTMLInputElement).value).toBe('')
      expect(wrapper.find('.login-alert').exists()).toBe(true)
    }
    expect(count).toBe(3)
    const posts = fetchMock.mock.calls.filter(([url]) => url === '/api/v1/auth/login')
    expect(posts.map(([,init]) => {
      const { captchaId, captchaCode } = JSON.parse(String(init!.body))
      return [captchaId,captchaCode]
    })).toEqual([['1','ABCD'], ['2','BCDE']])
    wrapper.unmount()
  })
})
