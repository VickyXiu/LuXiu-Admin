<script setup lang="ts">
import { onBeforeUnmount } from 'vue'
import { useMotionDisabled } from '../appearance/motion'

const disabled = useMotionDisabled()
const transition = ['height', 'opacity', 'padding-block', 'margin-block']
  .map(key => key + ' var(--motion-fold) var(--ease-standard)').join(', ')
const pending = new Map<Element, () => void>()
const madeInert = new WeakSet<Element>()
let parentHeight = 0

function beforeEnter(el: Element) {
  // v-show 恢复 display 之前先记下工具栏只剩常驻按钮时的高度。
  if (!disabled.value) parentHeight = el.parentElement?.offsetHeight ?? 0
}
function beforeLeave(el: Element) {
  if (!el.hasAttribute('inert')) {
    madeInert.add(el)
    el.setAttribute('inert', '')
  }
}
function finish(el: Element) {
  pending.get(el)?.()
  pending.delete(el)
  if (madeInert.delete(el)) el.removeAttribute('inert')
}

function fold(el: Element, expanding: boolean, done: () => void) {
  if (!(el instanceof HTMLElement) || disabled.value || document.documentElement.classList.contains('motion-off')) return done()
  // 窄屏的筛选区域是 display:contents，没有独立的盒子。仅过渡父表单高度，常驻按钮不淡出。
  const contents = getComputedStyle(el).display === 'contents'
  const box = contents ? el.parentElement : el
  if (!box) return done()
  const { style } = box
  const { height, overflow, opacity, paddingBlock, marginBlock, transition: previous } = style
  const border = box.offsetHeight - box.clientHeight
  const full = { height: box.scrollHeight + border + 'px', opacity, paddingBlock, marginBlock }
  if (contents && !expanding) {
    const display = el.style.display
    el.style.display = 'none'
    parentHeight = box.offsetHeight
    el.style.display = display
  }
  const collapsed = contents ? { height: parentHeight + 'px' }
    : { height: '0px', opacity: '0', paddingBlock: '0px', marginBlock: '0px' }
  pending.set(el, () => {
    Object.assign(style, { transition: 'none', height, overflow, opacity, paddingBlock, marginBlock })
    style.transition = previous
  })
  Object.assign(style, expanding ? collapsed : full, { overflow: 'hidden', transition: 'none' })
  // 在同一帧提交起点，浏览器负责计时。动画取消、偏好关闭或无高度差时也会正常结束。
  void box.offsetHeight
  Object.assign(style, expanding ? full : collapsed, { transition })
  const running = box.getAnimations?.().find(item => 'transitionProperty' in item && item.transitionProperty === 'height')
  if (running) void running.finished.then(done, done)
  else done()
}
function enter(el: Element, done: () => void) { fold(el, true, done) }
function leave(el: Element, done: () => void) { fold(el, false, done) }
onBeforeUnmount(() => pending.forEach((_, el) => finish(el)))
</script>

<template>
  <Transition :css="false"
    @before-enter="beforeEnter" @enter="enter" @after-enter="finish" @enter-cancelled="finish"
    @before-leave="beforeLeave" @leave="leave" @after-leave="finish" @leave-cancelled="finish">
    <slot />
  </Transition>
</template>
