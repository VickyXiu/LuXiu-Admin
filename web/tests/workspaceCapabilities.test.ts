import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, disposePinia } from 'pinia'
import { defineComponent, nextTick, ref, type App } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { afterEach, expect, it, vi } from 'vitest'
import NProgress from 'nprogress'
import { registerAccessDirectives } from '../src/directives/access'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { localeState } from '../src/modules/configuration/composables/messageStore'
import { installRouteProgress } from '../src/router/progress'
import progressCss from '../src/router/progress.css?raw'
import baseCss from '../src/assets/styles/base.css?raw'
import { matchesPinyin } from '../src/utils/pinyin'
import { renderQrDataUrl } from '../src/components/qrCode'
import QrCodeCanvas from '../src/components/QrCodeCanvas.vue'
import VideoPlayer from '../src/components/VideoPlayer.vue'

const media = vi.hoisted(() => ({
  create: vi.fn(), destroy: vi.fn(), pause: vi.fn(), on: vi.fn(), language: vi.fn(),
}))
vi.mock('xgplayer', () => ({
  default: class Player {
    constructor(options: unknown) { media.create(options) }
    destroy = media.destroy
    pause = media.pause
    on = media.on
    set lang(value: string) { media.language(value) }
  },
  Events: { ERROR: 'error' },
}))

afterEach(() => {
  vi.restoreAllMocks()
  vi.clearAllMocks()
})

it('directives react to account and permission changes and preserve the element’s own state', async () => {
  const pinia = createPinia()
  const store = useSessionStore(pinia)
  const activeCodes = ref(['users.view', 'users.manage'])
  const view = mount(defineComponent({
    setup: () => ({ activeCodes }),
    template: `<section>
      <button id="either" v-auth="activeCodes" disabled>View</button>
      <button id="both" v-auth.all="activeCodes">Edit</button>
      <span id="role" v-role="['TenantAdmin', 'SuperAdmin']">Admin</span>
      <span id="scoped" v-auth="'system.tenants.view'" v-role="'SuperAdmin'">System</span>
      <span id="custom" v-role.all="['User', 'auditor']">Audit</span>
      <span id="hidden" v-show="false" v-auth="'users.view'">Disabled</span>
      <span id="empty" v-auth.all="[]" v-role="'  '">Empty</span>
    </section>`,
  }), {
    global: { plugins: [pinia, { install: (app: App) => registerAccessDirectives(app, pinia) }] },
  })
  const denied = (id: string) => view.get('#' + id).element.matches('[data-auth-denied],[data-role-denied]')
  try {
    expect(baseCss).toContain('[data-auth-denied], [data-role-denied] { display: none !important; }')
    expect(denied('either')).toBe(true)
    expect(denied('role')).toBe(true)
    const user = { accountType: 888, isSuperAdmin: false, permissions: ['users.view', 'system.tenants.view'] } as Identity
    store.current = user
    expect(denied('either')).toBe(false)
    expect(view.get('#either').attributes('disabled')).toBeDefined()
    expect(denied('both')).toBe(true)
    expect(denied('role')).toBe(false)
    expect(denied('scoped')).toBe(true)
    expect(denied('empty')).toBe(true)
    expect(view.get<HTMLElement>('#hidden').element.style.display).toBe('none')
    activeCodes.value = ['users.view']
    await nextTick()
    expect(denied('both')).toBe(false)
    store.current = { ...user, accountType:777 }
    expect(denied('role')).toBe(true)
    expect(denied('custom')).toBe(true)
    store.current = { ...user, accountType:777, roleCodes:['auditor'] }
    expect(denied('custom')).toBe(false)
    store.current = { ...user, isSuperAdmin:true, accountType:999 }
    expect(denied('scoped')).toBe(false)
    store.current = { ...user, isSuperAdmin:true, accountType:999, mustChangePassword:true }
    expect(denied('scoped')).toBe(true)
    expect(denied('either')).toBe(true)
    store.current = null
    expect(denied('role')).toBe(true)
  } finally { view.unmount(); disposePinia(pinia) }
})

it('keeps route progress visible but stationary when motion is disabled', () => {
  const style = document.createElement('style')
  style.textContent = '#nprogress .bar { transition: transform .2s; transform: translateX(-70%) }' + progressCss
  const indicator = document.createElement('div')
  indicator.id = 'nprogress'
  const bar = document.createElement('div')
  bar.className = 'bar'
  indicator.append(bar)
  document.head.append(style)
  document.body.append(indicator)
  const root = document.documentElement
  try {
    root.classList.add('motion-off')
    expect(getComputedStyle(bar).transition).toBe('none')
    expect(getComputedStyle(bar).transform).toBe('none')
    expect(getComputedStyle(bar).display).not.toBe('none')
    root.classList.remove('motion-off')
    expect(getComputedStyle(bar).transform).toContain('translateX')
    expect(progressCss.split('@media (prefers-reduced-motion: reduce)')[1]).toContain('transform: none !important')
  } finally {
    root.classList.remove('motion-off')
    indicator.remove()
    style.remove()
  }
})

it('themed route progress stops on completion, rejection, redirects and errors, ignoring superseded guards', async () => {
  let active = false
  const start = vi.spyOn(NProgress, 'start').mockImplementation(() => { active = true; return NProgress })
  const done = vi.spyOn(NProgress, 'done').mockImplementation(() => { active = false; return NProgress })
  vi.spyOn(NProgress, 'isStarted').mockImplementation(() => active)
  const router = createRouter({
    history:createMemoryHistory(),
    routes:['home', 'blocked', 'redirect', 'failed', 'first', 'second'].map(name => ({
      path:'/' + name, component: { template:'<main />' },
    })),
  })
  installRouteProgress(router)
  let finishFirst!: () => void, finishSecond!: () => void
  router.beforeEach(to => {
    if (to.path === '/blocked') return false
    if (to.path === '/redirect') return '/home'
    if (to.path === '/failed') throw new Error('load failed')
    if (to.path === '/first') return new Promise<void>(resolve => { finishFirst = resolve })
    if (to.path === '/second') return new Promise<void>(resolve => { finishSecond = resolve })
  })
  expect(NProgress.settings.showSpinner).toBe(false)
  expect(progressCss).toContain('background: var(--td-brand-color)')
  await router.push('/home')
  await router.push('/blocked')
  await router.push('/redirect')
  expect(active).toBe(false)
  await expect(router.push('/failed')).rejects.toThrow('load failed')
  expect(active).toBe(false)
  const one = router.push('/first')
  await flushPromises()
  const two = router.push('/second')
  await flushPromises()
  finishFirst()
  await one
  expect(active).toBe(true)
  finishSecond()
  await two
  expect(active).toBe(false)
  expect(start).toHaveBeenCalledTimes(5)
  expect(done).toHaveBeenCalledTimes(5)
})

it.each(['yh', 'yonghu', 'Yong Hu', 'yhgl', '用户', '管理', ''])('tree search matches %s locally', query => {
  expect(matchesPinyin('企业用户管理', query)).toBe(true)
})
it('does not match scattered initials and keeps literal database identifiers searchable', () => {
  expect(matchesPinyin('用户管理', 'yl')).toBe(false)
  expect(matchesPinyin('sys_Tenant_detail', 'tenant_')).toBe(true)
  expect(matchesPinyin('sys_Tenant_detail', 'yh')).toBe(false)
})

it('encodes locally with a quiet zone, redraws on changes and clears an empty or invalid value', async () => {
  const pixels: Uint8ClampedArray[] = []
  const ctx = {
    clearRect: vi.fn(),
    createImageData: (size: number) => ({ data: new Uint8ClampedArray(4 * size * size) }),
    putImageData: (image: ImageData) => { pixels.push(image.data) },
  }
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(ctx as unknown as CanvasRenderingContext2D)
  vi.spyOn(HTMLCanvasElement.prototype, 'toDataURL').mockReturnValue('data:image/png;base64,AA==')
  const view = mount(QrCodeCanvas, { props: { value:'internal-content', label:'Binding code' } })
  try {
    await flushPromises()
    const canvas = view.get<HTMLCanvasElement>('canvas')
    expect(canvas.element.width).toBe(224)
    expect(canvas.attributes('aria-label')).toBe('Binding code')
    expect(view.html()).not.toContain('internal-content')
    const first = pixels[0]
    expect(first.slice(0, 224 * 4).every(value => value === 255)).toBe(true)
    expect(first.includes(0)).toBe(true)
    await view.setProps({ value:'new-value' })
    expect(pixels).toHaveLength(2)
    expect(pixels[1].some((value, i) => value !== first[i])).toBe(true)
    await view.setProps({ size:160 })
    expect(canvas.element.height).toBe(160)
    await view.setProps({ value:'' })
    expect(pixels).toHaveLength(3)
    await view.setProps({ value:'X'.repeat(5000) })
    await flushPromises()
    expect(view.emitted('error')).toHaveLength(1)
    expect(pixels).toHaveLength(3)
    expect(await renderQrDataUrl('')).toBe('')
    expect(await renderQrDataUrl('local')).toMatch(/^data:image\/png;base64,/)
  } finally { view.unmount() }
})

it('loads the player on demand, tracks language, replaces the source and releases it on unmount', async () => {
  const previous = localeState.code
  localeState.code = 'zh-CN'
  const view = mount(VideoPlayer, { props:{ src:'', label:'View clip' } })
  try {
    await flushPromises()
    expect(media.create).not.toHaveBeenCalled()
    await view.setProps({ src:'/files/clip.mp4', poster:'/files/cover.png', autoplay:true })
    await vi.waitFor(() => expect(media.create).toHaveBeenCalledTimes(1))
    expect(media.create).toHaveBeenCalledWith(expect.objectContaining({
      url: location.origin + '/files/clip.mp4', poster: location.origin + '/files/cover.png',
      autoplay:true, lang:'zh-cn', playsinline:true, width:'100%', height:'100%',
    }))
    const [, onError] = media.on.mock.calls[0]
    onError(new Error('decode'))
    expect(view.emitted('error')).toHaveLength(1)
    localeState.code = 'en-US'
    await nextTick()
    expect(media.language).toHaveBeenCalledWith('en')
    await view.setProps({ src:'blob:' + location.origin + '/second' })
    await vi.waitFor(() => expect(media.create).toHaveBeenCalledTimes(2))
    expect(media.destroy).toHaveBeenCalledTimes(1)
    onError(new Error('stale'))
    expect(view.emitted('error')).toHaveLength(1)
  } finally { view.unmount(); localeState.code = previous }
  expect(media.destroy).toHaveBeenCalledTimes(2)
})

it('blocks non-local video and poster URLs without starting the player', async () => {
  const view = mount(VideoPlayer, { props:{ src:'https://outside.invalid/video' } })
  try {
    await flushPromises()
    expect(view.find('[role=alert]').exists()).toBe(true)
    await view.setProps({ src:'/files/clip.mp4', poster:'//outside.invalid/cover' })
    await flushPromises()
    expect(view.emitted('error')).toHaveLength(2)
    expect(media.create).not.toHaveBeenCalled()
    await view.setProps({ src:'' })
    expect(view.find('[role=alert]').exists()).toBe(false)
  } finally { view.unmount() }
})
