import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { nextTick } from 'vue'
import AppearanceControls from '../src/components/AppearanceControls.vue'
import { appearance, changeAppearance } from '../src/appearance/useAppearance'
import { stopThemeTransition } from '../src/appearance/motion'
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
