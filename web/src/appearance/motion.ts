import { inject, nextTick, type InjectionKey, type Ref } from 'vue'
import { useMediaQuery } from '@vueuse/core'

export const motionDisabledKey: InjectionKey<Readonly<Ref<boolean>>> = Symbol('motion-disabled')
export const useMotionDisabled = () => inject(motionDisabledKey, () => useMediaQuery('(prefers-reduced-motion: reduce)'), true)

let active: ViewTransition | undefined
let revision = 0

/** 只有用户主动切换明暗时才捕获快照。快速连点、跨页签同步或重置须以最后一次操作为准。 */
export function stopThemeTransition() {
  revision++
  active?.skipTransition()
  active = undefined
  const root = document.documentElement
  delete root.dataset.themeReveal
  root.style.removeProperty('--reveal-at')
  root.style.removeProperty('--reveal-radius')
}

export function transitionTheme(event: MouseEvent | undefined, commit: () => void) {
  stopThemeTransition()
  const root = document.documentElement
  if (!document.startViewTransition || root.classList.contains('motion-off') ||
    window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) {
    commit()
    return
  }
  const id = revision
  const fade = root.dataset.themeTransition === 'fade'
  if (!fade) {
    // 键盘激活时以触发按钮中心为圆心。
    const bounds = event?.currentTarget instanceof Element ? event.currentTarget.getBoundingClientRect() : undefined
    const pointer = event && (event.detail || event.clientX || event.clientY)
    const x = pointer ? event.clientX : bounds ? bounds.left + bounds.width / 2 : innerWidth / 2
    const y = pointer ? event.clientY : bounds ? bounds.top + bounds.height / 2 : innerHeight / 2
    const radius = Math.ceil(Math.hypot(Math.max(x, innerWidth - x), Math.max(y, innerHeight - y)))
    root.style.setProperty('--reveal-at', x + 'px ' + y + 'px')
    root.style.setProperty('--reveal-radius', radius + 'px')
  }
  root.dataset.themeReveal = fade ? 'fade' : 'circle'
  let applied = false
  function update() {
    if (id !== revision || applied) return
    applied = true
    commit()
    return nextTick()
  }
  function finish() {
    if (id !== revision) return
    update()
    active = undefined
    stopThemeTransition()
  }
  try {
    active = document.startViewTransition(update)
    // 切到后台、快照失败或被下一次切换打断时仍要应用选择。
    void active.ready.catch(update)
    void active.finished.then(finish, finish)
  } catch {
    finish()
  }
}
