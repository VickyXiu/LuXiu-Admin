import motionCss from '../src/assets/styles/motion.css?raw'
import workspaceCss from '../src/layout/workspace.css?raw'
import dialogCss from 'tdesign-vue-next/es/dialog/style/index.css?raw'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { nextTick } from 'vue'
import FilterToolbar from '../src/components/FilterToolbar.vue'
import AppearanceControls from '../src/components/AppearanceControls.vue'
import { appearance, changeAppearance } from '../src/appearance/useAppearance'
import { finishThemeTransition, stopThemeTransition, transitionTheme } from '../src/appearance/motion'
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
  vi.stubGlobal('innerWidth', 1920)
  vi.stubGlobal('innerHeight', 911)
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

it.each(['circle','fade'])('captures the desktop body and its portals without a root scrollbar for %s', async kind => {
  const { jobs } = installTransition()
  const host = document.createElement('div')
  host.className = 'workspace'
  host.innerHTML = '<main class="workspace-main"></main>'
  const style = document.createElement('style')
  // jsdom 不计算 @media 宽度，直接在桌面断点下验证两次捕获和清理。
  style.textContent = ':root{--page:#f4f7fb} :root[data-mode=dark]{--page:#181818}' +
    (workspaceCss + motionCss).replaceAll('@media screen and (width > 900px)', '@media all')
  document.head.append(style)
  document.body.append(host)
  root.dataset.themeTransition = kind
  try {
    transitionTheme(undefined, () => { root.dataset.mode = 'dark' })
    const check = () => {
      expect(getComputedStyle(root).getPropertyValue('view-transition-name')).toBe('none')
      expect(getComputedStyle(root).overflow).toBe('clip')
      expect(getComputedStyle(root).getPropertyValue('scrollbar-gutter')).toBe('auto')
      expect(getComputedStyle(document.body).getPropertyValue('view-transition-name')).toBe('root')
      expect(getComputedStyle(document.body).backgroundColor).toBe(root.dataset.mode === 'dark' ? 'rgb(24, 24, 24)' : 'rgb(244, 247, 251)')
      expect(getComputedStyle(host.firstElementChild!).overflow).toBe('auto')
    }
    check()
    await jobs[0].apply()
    check()
    jobs[0].finish()
    await flushPromises()
    expect(root.dataset.themeReveal).toBeUndefined()
    expect(getComputedStyle(root).overflow).not.toBe('clip')
    expect(getComputedStyle(document.body).getPropertyValue('view-transition-name')).not.toBe('root')
  } finally { host.remove(); style.remove() }
})

it.each([['login-screen', 'all'], ['workspace', 'not all']])('keeps the document scrollable outside desktop capture (%s)', async (surface, media) => {
  const { jobs } = installTransition()
  const host = document.createElement('div')
  host.className = surface
  const style = document.createElement('style')
  style.textContent = motionCss.replace('@media screen and (width > 900px)', '@media ' + media)
  document.head.append(style)
  document.body.append(host)
  try {
    transitionTheme(undefined, () => { root.dataset.mode = 'dark' })
    expect(root.dataset.themeReveal).toBeTruthy()
    expect(getComputedStyle(root).overflow).not.toBe('clip')
    expect(getComputedStyle(document.body).getPropertyValue('view-transition-name')).not.toBe('root')
    await jobs[0].apply()
    jobs[0].finish()
    await flushPromises()
  } finally { host.remove(); style.remove() }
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

it('finishes a pending reveal on motion-off without discarding the requested mode', async () => {
  const { jobs } = installTransition()
  const view = mount(AppearanceControls)
  try {
    await view.get('.mode-trigger').trigger('click')
    root.classList.add('motion-off')
    finishThemeTransition()
    await flushPromises()
    expect(jobs[0].skipTransition).toHaveBeenCalledOnce()
    expect(appearance.mode).toBe('dark')
    expect(root.dataset.themeReveal).toBeUndefined()
    expect(root.style.getPropertyValue('--reveal-radius')).toBe('')
  } finally { view.unmount() }
})

it('puts the 480ms circular mask above the static snapshot and crossfades separately in 260ms', () => {
  expect(motionCss).toContain('--motion-reveal: 480ms;')
  expect(motionCss).toContain('--motion-crossfade: 260ms;')
  expect(motionCss).toMatch(/\[data-theme-reveal=circle\]::view-transition-old\(root\)\s*\{\s*z-index: 1;\s*animation: none;/)
  expect(motionCss).toMatch(/\[data-theme-reveal=circle\]::view-transition-new\(root\)\s*\{\s*z-index: 2;\s*animation: reveal-theme var\(--motion-reveal\) var\(--ease-standard\) both;/)
  expect(motionCss).toContain('circle(var(--reveal-radius) at var(--reveal-at))')
  expect(motionCss).toMatch(/\[data-theme-reveal=fade\]::view-transition-old\(root\),\s*:root\[data-theme-reveal=fade\]::view-transition-new\(root\) \{ animation-duration: var\(--motion-crossfade\)/)
  const reduced = motionCss.split('@media (prefers-reduced-motion: reduce)')[1]
  expect(reduced).toContain('::view-transition-new(root)')
  expect(reduced).toMatch(/\*, \*::before, \*::after \{\s*transition: none !important;\s*animation: none !important;/)
})

it.each([
  ['fade-slide','0','translate3d(20px, 0, 0)','0.24s'],
  ['fade','0','','0.24s'],
  ['fade-up','0','translate3d(0, 16px, 0)','0.24s'],
  ['fade-scale','0','scale(.96)','0.24s'],
  ['slide-left','.2','translate3d(36px, 0, 0)','0.26s'],
  ['none','','',''],
])('runs %s only when a fresh or pre-mounted page becomes visible', (name,opacity,transform,duration) => {
  const style = document.createElement('style')
  style.textContent = motionCss
  document.head.append(style)
  const host = document.createElement('main')
  host.className = 'content'
  host.dataset.pageTransition = name
  host.innerHTML = '<div class="workspace-page" hidden></div>'
  document.body.append(host)
  const page = host.firstElementChild as HTMLElement
  const computed = () => getComputedStyle(page)
  try {
    expect(computed().animationName).not.toContain('page-')
    page.hidden = false
    if (name === 'none') {
      expect(computed().animationName).not.toContain('page-')
      return
    }
    const frame = motionCss.split('@keyframes page-' + name + ' {')[1].split('}')[0]
    expect(frame).toContain('opacity: ' + opacity + ';')
    if (transform) expect(frame).toContain('transform: ' + transform + ';')
    else expect(frame).not.toContain('transform')
    expect(computed().animationName).toBe('page-' + name)
    expect(computed().animationDuration).toBe(duration)
    expect(computed().animationFillMode).toBe('backwards')
    root.classList.add('motion-off')
    expect(computed().animation).toBe('none')
    root.classList.remove('motion-off')
    expect(computed().animationName).toBe('page-' + name)
    page.innerHTML = '<div class="table-maximized"></div>'
    expect(computed().animation).toBe('none')
  } finally { host.remove(); style.remove() }
})

it('keeps the native drop, scale and spring keyframes distinct and overrides the inline mouse origin', () => {
  expect(motionCss).not.toContain('tDialogZoom')
  expect(motionCss).toContain('transform-origin: center !important')
  expect(motionCss).toMatch(/@keyframes dialog-drop-in \{\s*from \{ transform: translateY\(-18px\); opacity: 0;/)
  expect(motionCss).toMatch(/@keyframes dialog-scale-in \{\s*from \{ transform: scale\(\.92\); opacity: 0;/)
  expect(motionCss).toContain('translateY(14px) scale(.92)')
  expect(motionCss).toContain('68% { transform: translateY(-2px) scale(1.018); opacity: 1; }')
})

it.each([
  ['native','dialog-drop-in','dialog-drop-out','0.22s'],
  ['scale','dialog-scale-in','dialog-scale-out','0.22s'],
  ['spring','dialog-spring-in','dialog-scale-out','0.3s'],
  ['none','none','none',''],
])('applies %s to direct mounts, managed entry and exit on TDesign overlays', (mode,enter,leave,duration) => {
  const style = document.createElement('style')
  style.textContent = dialogCss + '\n' + motionCss
  const overlay = document.createElement('div')
  overlay.innerHTML = '<div class="t-dialog__mask"></div><div class="t-dialog"></div>'
  document.head.append(style)
  document.body.append(overlay)
  const panel = () => getComputedStyle(overlay.querySelector('.t-dialog')!)
  const mask = () => getComputedStyle(overlay.querySelector('.t-dialog__mask')!)
  try {
    root.dataset.dialogTransition = mode
    for (const managed of [false,true]) {
      overlay.className = 't-dialog__ctx' + (managed ? ' t-dialog-zoom__vue-enter-active' : '')
      expect(panel().transformOrigin).toBe('center')
      if (mode === 'none') {
        expect(panel().animation).toBe('none')
        expect(panel().transition).toBe('none')
        expect(mask().animation).toBe('none')
        expect(mask().transition).toBe('none')
        continue
      }
      expect(panel().animationName).toBe(enter)
      expect(panel().animationDuration).toBe(duration)
      expect(panel().animationFillMode).toBe('backwards')
      expect(mask().animationName).toBe('dialog-mask-in')
      if (managed) {
        expect(panel().animationPlayState).toBe('paused')
        overlay.classList.add('t-dialog-zoom__vue-enter-to')
        expect(panel().animationPlayState).toBe('running')
      }
      overlay.className = 't-dialog__ctx t-dialog-zoom__vue-leave-active t-dialog-zoom__vue-leave-to'
      expect(panel().animationName).toBe(leave)
      expect(panel().animationPlayState).toBe('running')
      expect(mask().animationName).not.toBe('dialog-mask-in')
    }
    overlay.className = 't-dialog__ctx'
    root.classList.add('motion-off')
    expect(panel().animation).toBe('none')
    expect(mask().animation).toBe('none')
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

it('folds the toolbar with a grid track and retains its draft without any height measurements', async () => {
  const view = mount(FilterToolbar, { props:{ expanded:true }, slots:{ default:'<input />' } })
  const box = view.get<HTMLElement>('.toolbar-fold').element
  try {
    const measurement = vi.spyOn(box, 'scrollHeight', 'get')
    await view.get('input').setValue('保留')
    await view.setProps({ expanded:false })
    expect(box.style.display).toBe('none')
    expect(box.hasAttribute('inert')).toBe(true)
    await view.setProps({ expanded:true })
    expect(box.style.height + box.style.display).toBe('')
    expect(view.get('input').element.value).toBe('保留')
    expect(measurement).not.toHaveBeenCalled()
    expect(motionCss).toContain('grid-template-rows var(--motion-fold)')
    expect(motionCss).toContain('grid-template-rows:0fr')
  } finally { view.unmount() }
})

it('folds the filter row alone and leaves persistent actions accessible', async () => {
  const view = mount(FilterToolbar, { props:{ expanded:true },
    slots:{ default:'<input />', actions:'<button type="button">执行</button>' } })
  try {
    await view.setProps({ expanded:false })
    expect(view.get<HTMLElement>('.filter-fold').element.style.display).toBe('none')
    expect(view.get('.toolbar-actions button').isVisible()).toBe(true)
    expect(view.get('.toolbar-fold').element.hasAttribute('inert')).toBe(false)
    await view.get('form').trigger('submit')
    expect(view.emitted('search')).toBeUndefined()
    await view.setProps({ expanded:true })
    expect(view.get<HTMLElement>('.filter-fold').element.style.display).toBe('')
    await view.get('form').trigger('submit')
    expect(view.emitted('search')).toHaveLength(1)
  } finally { view.unmount() }
})

it('removes departing menu flyouts and their panels from hit testing without disabling unrelated popups', () => {
  const style = document.createElement('style')
  style.textContent = motionCss
  const outer = document.createElement('div')
  outer.className = 't-popup t-popup--animation-leave-active'
  outer.innerHTML = '<div class="group-fly"><ul class="t-menu__popup-wrapper" style="pointer-events:auto"><li><button>Item</button></li></ul></div>'
  document.head.append(style)
  document.body.append(outer)
  try {
    const panel = outer.firstElementChild!
    expect(getComputedStyle(outer).display).not.toBe('none')
    for (const element of [outer, panel, panel.querySelector('button')!]) {
      expect(getComputedStyle(element).pointerEvents).toBe('none')
    }
    outer.classList.remove('t-popup--animation-leave-active')
    expect(getComputedStyle(panel).pointerEvents).not.toBe('none')
    outer.classList.add('t-popup--animation-leave-active')
    panel.className = 'workspace-popover'
    expect(getComputedStyle(outer).pointerEvents).not.toBe('none')
  } finally { outer.remove(); style.remove() }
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
    const overlay = document.createElement('div')
    overlay.className = 't-popup t-popup--animation-enter-active t-popup--animation-enter-from'
    host.append(overlay)
    overlay.append(popup)
    popup.className = 'workspace-popover'
    expect(getComputedStyle(popup).transform).toContain('translateY(-4px)')
    popup.className = 'group-fly'
    expect(getComputedStyle(popup).transform).toContain('translateX(-4px)')
    host.dir = 'rtl'
    expect(getComputedStyle(popup).transform).toContain('translateX(4px)')
    const field = host.querySelector('.t-input')!
    expect(getComputedStyle(field).transitionDuration).toBe('0.16s')
    expect(getComputedStyle(host.querySelector('td')!).transitionDuration).toBe('0.16s')
    expect(getComputedStyle(host.querySelector('.t-drawer__content-wrapper')!).transitionDuration).toBe('0.2s')
    root.classList.add('motion-off')
    expect(getComputedStyle(field).transition).toBe('none')
  } finally { host.remove(); style.remove() }
})
