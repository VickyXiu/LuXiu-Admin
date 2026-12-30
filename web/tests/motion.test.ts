import motionCss from '../src/assets/styles/motion.css?raw'
import dialogCss from 'tdesign-vue-next/es/dialog/style/index.css?raw'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { nextTick, ref } from 'vue'
import FilterToolbar from '../src/components/FilterToolbar.vue'
import MenuTree from '../src/layout/MenuTree.vue'
import { FolderIcon } from 'tdesign-icons-vue-next'
import AppearanceControls from '../src/components/AppearanceControls.vue'
import { appearance, changeAppearance } from '../src/appearance/useAppearance'
import { motionDisabledKey, stopThemeTransition, transitionTheme } from '../src/appearance/motion'
import { DEFAULT_LOGIN_APPEARANCE, readLoginAppearance } from '../src/appearance/preferences'

const root = document.documentElement
const original = Object.getOwnPropertyDescriptor(document, 'startViewTransition')

function installTransition() {
  const jobs: { apply: () => Promise<void>; finish: () => void; skipTransition: () => void }[] = []
  const start = vi.fn((commit: () => Promise<void>) => {
    let finish!: () => void
    const finished = new Promise<void>(resolve => { finish = resolve })
    const skipTransition = vi.fn(finish)
    jobs.push({ apply: commit, finish, skipTransition })
    return { ready: Promise.resolve(), finished, skipTransition }
  })
  Object.defineProperty(document, 'startViewTransition', { configurable: true, value: start })
  return { jobs, start }
}

beforeEach(() => changeAppearance(DEFAULT_LOGIN_APPEARANCE))
afterEach(() => {
  stopThemeTransition()
  if (original) Object.defineProperty(document, 'startViewTransition', original)
  else Reflect.deleteProperty(document, 'startViewTransition')
  root.classList.remove('motion-off')
  delete root.dataset.themeTransition
  changeAppearance(DEFAULT_LOGIN_APPEARANCE)
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

it('reveals the new mode from the header click, covers the far corner and removes transient styles', async () => {
  const { jobs, start } = installTransition()
  const view = mount(AppearanceControls)
  try {
    await view.get('.mode-trigger').trigger('click',{clientX:55,clientY:90,detail:1})
    expect(start).toHaveBeenCalledOnce()
    expect(root.dataset.themeReveal).toBe('circle')
    expect(root.style.getPropertyValue('--reveal-at')).toBe('55px 90px')
    expect(root.style.getPropertyValue('--reveal-radius')).toBe(Math.ceil(Math.hypot(innerWidth-55, innerHeight-90))+'px')
    expect(readLoginAppearance().mode).toBe('dark')
    expect(appearance.mode).toBe('light')
    await jobs[0].apply()
    expect(root.dataset.mode).toBe('dark')
    jobs[0].finish()
    await flushPromises()
    expect(root.dataset.themeReveal).toBeUndefined()
    expect(root.style.getPropertyValue('--reveal-at')).toBe('')
  } finally { view.unmount() }
})

it('uses the keyboard trigger center and lets the latest click win over an earlier snapshot', async () => {
  const { jobs } = installTransition()
  const view = mount(AppearanceControls)
  try {
    const trigger = view.get('.mode-trigger')
    vi.spyOn(trigger.element,'getBoundingClientRect').mockReturnValue(new DOMRect(30,40,50,30))
    await trigger.trigger('click')
    expect(root.style.getPropertyValue('--reveal-at')).toBe('55px 55px')
    await trigger.trigger('click')
    expect(jobs[0].skipTransition).toHaveBeenCalledOnce()
    await jobs[1].apply()
    await jobs[0].apply()
    expect(readLoginAppearance().mode).toBe('light')
    expect(appearance.mode).toBe('light')
    expect(root.dataset.themeReveal).toBe('circle')
    changeAppearance({theme:'sky',mode:'dark'})
    await jobs[1].apply()
    expect(appearance).toMatchObject({theme:'sky',mode:'dark'})
    expect(root.dataset.themeReveal).toBeUndefined()
  } finally { view.unmount() }
})

it('uses a native cross fade in the drawer and ignores the already selected mode', async () => {
  const { jobs, start } = installTransition()
  root.dataset.themeTransition = 'fade'
  const view = mount(AppearanceControls,{props:{inline:true}})
  try {
    const modes = view.findAll('.mode-options button')
    await modes[0].trigger('click')
    expect(start).not.toHaveBeenCalled()
    await modes[1].trigger('click')
    expect(root.dataset.themeReveal).toBe('fade')
    expect(root.style.getPropertyValue('--reveal-at')).toBe('')
    await jobs[0].apply()
    expect(modes[1].attributes('aria-pressed')).toBe('true')
  } finally { view.unmount() }
})

it.each(['off','reduced','unsupported','throw','skipped'])('keeps the theme usable with %s transitions', async reason => {
  const { start } = installTransition()
  if (reason === 'off') root.classList.add('motion-off')
  if (reason === 'reduced') vi.stubGlobal('matchMedia', () => ({matches:true}))
  if (reason === 'unsupported') Reflect.deleteProperty(document,'startViewTransition')
  if (reason === 'throw') start.mockImplementationOnce(() => { throw new Error('not available') })
  if (reason === 'skipped') start.mockImplementationOnce(() => ({
    ready:Promise.reject(new Error('skipped')), finished:Promise.resolve(), skipTransition:vi.fn(),
  }))
  const view = mount(AppearanceControls)
  try {
    await view.get('.mode-trigger').trigger('click')
    await nextTick()
    expect(start).toHaveBeenCalledTimes(['throw','skipped'].includes(reason) ? 1 : 0)
    expect(appearance.mode).toBe('dark')
    expect(readLoginAppearance().mode).toBe('dark')
    expect(root.dataset.themeReveal).toBeUndefined()
  } finally { view.unmount() }
})

it('restores focus after the real palette leave transition completes', async () => {
  const view = mount(AppearanceControls, {attachTo:document.body,global:{stubs:{transition:false}}})
  try {
    const trigger = view.get('.theme-trigger')
    await trigger.trigger('click')
    await nextTick()
    const sheet = document.querySelector<HTMLDialogElement>('dialog.theme-chooser')!
    expect(sheet.contains(document.activeElement)).toBe(true)
    sheet.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}))
    await vi.waitFor(() => {
      expect(sheet.isConnected).toBe(false)
      expect(document.activeElement).toBe(trigger.element)
    })
  } finally { view.unmount() }
})

it('keeps the native, scale, spring and disabled dialog modes on TDesign overlays', () => {
  const style = document.createElement('style')
  style.textContent = dialogCss + '\n' + motionCss
  const overlay = document.createElement('div')
  overlay.className = 't-dialog-zoom__vue-enter-active'
  overlay.innerHTML = '<div class="t-dialog__mask"></div><div class="t-dialog"></div>'
  document.head.append(style)
  document.body.append(overlay)
  const panel = () => getComputedStyle(overlay.querySelector('.t-dialog')!)
  try {
    root.dataset.dialogTransition = 'native'
    expect(panel().animationName).toBe('tDialogZoomIn')
    root.dataset.dialogTransition = 'scale'
    expect(panel().animationName).toBe('dialog-scale-in')
    expect(panel().animationPlayState).toBe('paused')
    expect(panel().animationFillMode).toBe('both')
    overlay.classList.add('t-dialog-zoom__vue-enter-to')
    expect(panel().animationPlayState).toBe('running')
    root.dataset.dialogTransition = 'spring'
    expect(panel().animationName).toBe('dialog-spring-in')
    expect(panel().animationPlayState).toBe('running')
    overlay.className = 't-dialog-zoom__vue-leave-active t-dialog-zoom__vue-leave-to'
    expect(panel().animationName).toBe('dialog-scale-in')
    expect(panel().animationDirection).toBe('reverse')
    expect(panel().animationPlayState).toBe('running')
    root.dataset.dialogTransition = 'none'
    expect(panel().animation).toBe('none')
    expect(getComputedStyle(overlay.querySelector('.t-dialog__mask')!).animation).toBe('none')
    expect(getComputedStyle(overlay.querySelector('.t-dialog__mask')!).transition).toBe('none')
    expect(panel().transition).toBe('none')
    root.dataset.dialogTransition = 'spring'
    root.classList.add('motion-off')
    expect(panel().animation).toBe('none')
  } finally {
    delete root.dataset.dialogTransition
    overlay.remove()
    style.remove()
  }
})

it.each([0,1])('recovers the button center from the original target after a forwarded click (detail=%i)', detail => {
  installTransition()
  const button = document.createElement('button')
  const icon = document.createElement('span')
  button.append(icon)
  vi.spyOn(button, 'getBoundingClientRect').mockReturnValue(new DOMRect(24,40,40,32))
  const event = new MouseEvent('click',{ bubbles:true, detail, clientX:detail * 25, clientY:detail * 41 })
  icon.dispatchEvent(event)
  expect(event.currentTarget).toBeNull()
  transitionTheme(event, vi.fn())
  expect(root.style.getPropertyValue('--reveal-at')).toBe('44px 56px')
})

function watchFold(element: HTMLElement, height: number) {
  let finish!: () => void
  const finished = new Promise<void>(resolve => { finish = resolve })
  Object.defineProperty(element,'scrollHeight',{ configurable:true, get:() => height })
  const animations = vi.fn(() => [{ transitionProperty:'height', finished }])
  Object.defineProperty(element,'getAnimations',{ configurable:true, value:animations })
  return { finish, animations }
}

it('folds a toolbar between zero and its measured height and leaves no animation styles behind', async () => {
  const disabled = ref(false)
  const view = mount(FilterToolbar, { props:{expanded:false}, attachTo:document.body,
    global:{ provide:{ [motionDisabledKey]:disabled }, stubs:{ transition:false } }, slots:{default:'<input />'} })
  try {
    const box = view.get<HTMLElement>('form').element
    const enter = watchFold(box,144)
    await view.setProps({expanded:true})
    expect(box.style.height).toBe('144px')
    expect(box.style.overflow).toBe('hidden')
    expect(box.style.transition).toContain('height var(--motion-fold) var(--ease-standard)')
    expect(box.style.transition).toContain('opacity')
    enter.finish()
    await flushPromises()
    expect(box.style.height + box.style.overflow + box.style.transition).toBe('')
    const leave = watchFold(box,144)
    await view.setProps({expanded:false})
    expect(box.style.height).toBe('0px')
    expect(box.hasAttribute('inert')).toBe(true)
    await view.setProps({expanded:true})
    leave.finish()
    await flushPromises()
    expect(box.hasAttribute('inert')).toBe(false)
    expect(box.style.display + box.style.height + box.style.transition).toBe('')
    disabled.value = true
    leave.animations.mockClear()
    await view.setProps({expanded:false})
    expect(box.style.display).toBe('none')
    expect(leave.animations).not.toHaveBeenCalled()
    expect(box.hasAttribute('inert')).toBe(false)
  } finally { view.unmount() }
})

it('animates the row containing display:contents filters without collapsing the persistent actions', async () => {
  const style = document.createElement('style')
  style.textContent = '.filter-fields { display:contents }'
  document.head.append(style)
  const view = mount(FilterToolbar, {props:{expanded:true}, attachTo:document.body, global:{ stubs:{ transition:false } },
    slots:{ default:'<input />', actions:'<button type="button">Action</button>' } })
  try {
    const box = view.get<HTMLElement>('form').element
    const fields = view.get<HTMLElement>('.filter-fields').element
    const height = () => fields.style.display === 'none' ? 40 : 132
    for (const key of ['offsetHeight','clientHeight']) Object.defineProperty(box,key,{ get:height })
    const leave = watchFold(box,132)
    await view.setProps({expanded:false})
    expect(box.style.height).toBe('40px')
    expect(box.style.opacity).toBe('')
    expect(view.get('.toolbar-actions').isVisible()).toBe(true)
    leave.finish()
    await flushPromises()
    expect(fields.style.display).toBe('none')
    expect(box.style.overflow + box.style.height).toBe('')
    const enter = watchFold(box,132)
    await view.setProps({expanded:true})
    expect(box.style.height).toBe('132px')
    enter.finish()
    await flushPromises()
    expect(box.style.height + box.style.transition).toBe('')
    expect(view.get('input').isVisible()).toBe(true)
  } finally { view.unmount(); style.remove() }
})

it('keeps the retiring submenu in flow until its height transition completes and skips motion on request', async () => {
  const nodes = [{key:'group',label:'Group',icon:FolderIcon,children:[{key:'item',label:'Item',path:'/item',icon:FolderIcon}]}]
  const view = mount(MenuTree, { attachTo:document.body, props:{ nodes, path:'/item', depth:0, expanded:new Set(['group']) },
    global:{ stubs:{transition:false, MenuBadge:true} } })
  try {
    const box = view.get<HTMLElement>('li > .menu-level').element
    const leave = watchFold(box,72)
    await view.setProps({expanded:new Set<string>()})
    expect(box.isConnected).toBe(true)
    expect(box.style.height).toBe('0px')
    expect(box.getAttribute('inert')).toBe('')
    leave.finish()
    await flushPromises()
    expect(box.isConnected).toBe(false)
    expect(box.style.height + box.style.transition + box.style.overflow).toBe('')
    expect(box.style.getPropertyValue('--depth')).toBe('1')
    root.classList.add('motion-off')
    await view.setProps({expanded:new Set(['group'])})
    expect(view.get<HTMLElement>('li > .menu-level').element.style.transition).toBe('')
  } finally { view.unmount() }
})

it('anchors popups, reverses flyouts in RTL and keeps field, drawer and row feedback on the common timing scale', () => {
  const style = document.createElement('style')
  style.textContent = motionCss
  document.head.append(style)
  const host = document.createElement('section')
  host.innerHTML = '<div class="workspace-popup-enter-active workspace-popup-enter-from"></div><div class="t-input"></div><div class="t-drawer__content-wrapper"></div><table class="t-table"><tbody><tr><td></td></tr></tbody></table>'
  document.body.append(host)
  try {
    const popup = host.firstElementChild!
    expect(getComputedStyle(popup).transform).toContain('translateY(-4px)')
    expect(getComputedStyle(popup).transformOrigin).toBe('center top')
    popup.classList.add('group-fly')
    expect(getComputedStyle(popup).transform).toContain('translateX(-4px)')
    host.dir = 'rtl'
    expect(getComputedStyle(popup).transform).toContain('translateX(4px)')
    const field = host.querySelector('.t-input')!
    expect(getComputedStyle(field).transitionDuration).toBe('0.16s')
    expect(getComputedStyle(host.querySelector('td')!).transitionDuration).toBe('0.16s')
    expect(getComputedStyle(host.querySelector('.t-drawer__content-wrapper')!).transitionDuration).toBe('0.2s')
    root.classList.add('motion-off')
    expect(getComputedStyle(field).transitionDuration).toBe('0s')
  } finally { host.remove(); style.remove() }
})
