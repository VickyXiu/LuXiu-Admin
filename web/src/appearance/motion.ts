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

/** 关闭动效时只跳过当前快照，保留本次切换的 update 和 finished 回调。 */
export function finishThemeTransition() {
  active?.skipTransition()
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
    // 组件转发的点击事件可能已结束分发。键盘或鼠标均优先从触发按钮中心展开。
    const trigger = event?.currentTarget instanceof Element ? event.currentTarget
      : event?.target instanceof Element ? event.target.closest('button') : undefined
    const bounds = trigger?.getBoundingClientRect()
    const pointer = event && (event.detail || event.clientX || event.clientY)
    const x = bounds?.width ? bounds.left + bounds.width / 2 : pointer ? event.clientX : innerWidth / 2
    const y = bounds?.height ? bounds.top + bounds.height / 2 : pointer ? event.clientY : innerHeight / 2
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
