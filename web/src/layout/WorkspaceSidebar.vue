<script setup lang="ts">
import { cn } from '../utils/cn'
import { Button as TButton, Drawer as TDrawer } from 'tdesign-vue-next'
import MenuBadge from './MenuBadge.vue'
import { computed, nextTick, onBeforeUnmount, onMounted, shallowReactive, ref, shallowRef, watch } from 'vue'
import { ChevronRightIcon as ArrowRight, CloseIcon as Close, MenuUnfoldIcon as Expand, MenuFoldIcon as Fold, AppIcon as GridIcon } from 'tdesign-icons-vue-next'
import BrandLogo from '../components/BrandLogo.vue'
import { localeState, t } from '../modules/localization/locale'
import { activeTrail, currentItem, menuTrail, personalItem, visitMenu, type MenuNode } from './navigation'
import MenuTree from './MenuTree.vue'
import { beside, focusRow, headingToPanel } from './floating'

const props = defineProps<{ dark?: boolean; brand?: { title: string; logoUrl: string }; hideAccount?: boolean; home?: string; path: string; nodes: MenuNode[]; rail: boolean; mobile: boolean }>()
const emit = defineEmits<{ navigate: [path: string]; toggle: [] }>()
const showing = defineModel<boolean>('showing', { default: false })
const rtl = computed(() => localeState.direction === 'rtl')
const narrow = computed(() => props.rail && !props.mobile)
const side = ref<HTMLElement>()
const account = computed(() => personalItem())
const expanded = shallowRef(new Set<string>())
interface FlyLevel {
  item: MenuNode
  trigger: HTMLElement
  left: number
  top: number
  visible: boolean
}
const levels = shallowRef<FlyLevel[]>([])
const panels = new Map<number, HTMLElement>()
let delay: ReturnType<typeof setTimeout> | undefined
let pointer: { depth: number; clientX: number; clientY: number; timeStamp: number } | undefined

function track(event: PointerEvent, depth: number) {
  if (event.pointerType === 'touch') return
  const { clientX, clientY, timeStamp } = event
  pointer = { depth, clientX, clientY, timeStamp }
}

function showCurrent() {
  expanded.value = new Set(activeTrail(props.nodes, props.path).slice(0, -1).map(node => node.key))
  void nextTick(() => {
    const current = side.value?.querySelector<HTMLElement>('[aria-current=page],.rail-root.active')
    current?.scrollIntoView?.({ block: 'nearest' })
  })
}

watch([() => props.path, () => props.nodes, narrow], () => {
  hide()
  showCurrent()
}, { immediate: true })
watch(() => props.mobile, () => { showing.value = false; hide() })

function choose(node: MenuNode) {
  if (node.children) {
    const branch = menuTrail(props.nodes, item => item.key === node.key)
    if (expanded.value.has(node.key)) branch.pop()
    expanded.value = new Set(branch.map(item => item.key))
  } else if (node.path || node.newTabUrl) {
    hide()
    showing.value = false
    visitMenu(node, path => emit('navigate', path))
  }
}

function keep() {
  clearTimeout(delay)
}

function hide(from = 0) {
  keep()
  if (pointer && pointer.depth >= from) pointer = undefined
  if (levels.value.length > from) levels.value = levels.value.slice(0, from)
}

function defer() {
  keep()
  delay = setTimeout(() => hide(), 245)
}

function place() {
  levels.value.forEach((level, depth) => {
    const panel = panels.get(depth)
    if (!panel || !level.trigger.isConnected) return
    const parent = depth ? panels.get(depth - 1) : side.value
    const rect = level.trigger.getBoundingClientRect()
    const box = parent?.getBoundingClientRect() ?? rect
    const result = beside({ left: box.left, right: box.right, top: rect.top, bottom: rect.bottom },
      panel.offsetWidth, panel.offsetHeight, rtl.value)
    Object.assign(level, result, { visible: true })
  })
}

function panelRef(el: unknown, depth: number) {
  if (el instanceof HTMLElement) panels.set(depth, el)
  else panels.delete(depth)
}

function hover(event: PointerEvent, item: MenuNode, depth: number) {
  if (event.pointerType === 'touch') return
  const trigger = event.currentTarget as HTMLElement
  const next = panels.get(depth)
  if (next && levels.value[depth]?.trigger !== trigger && pointer?.depth === depth &&
    event.timeStamp - pointer.timeStamp < 350 && headingToPanel(pointer, event, next.getBoundingClientRect())) {
    keep()
    delay = setTimeout(() => {
      if (trigger.isConnected && trigger.matches(':hover')) open(item, trigger, depth)
    }, 215)
    return
  }
  open(item, trigger, depth)
}

function open(item: MenuNode, trigger: HTMLElement, depth: number, focus = false) {
  keep()
  if (!item.children) {
    hide(depth)
    return
  }
  if (levels.value[depth]?.item.key !== item.key) {
    const level = shallowReactive({ item, trigger, top: 0, left: 0, visible: false }) as FlyLevel
    // Vue 不需要跟踪图标构造器；只更新定位数据。
    levels.value = [...levels.value.slice(0, depth), level]
  }
  void nextTick(() => {
    place()
    if (focus) void nextTick(() => panels.get(depth)?.querySelector<HTMLButtonElement>('button')?.focus())
  })
}

function activate(event: MouseEvent, item: MenuNode, depth: number) {
  if (item.children) open(item, event.currentTarget as HTMLElement, depth, event.detail === 0)
  else choose(item)
}

function collapseOne(depth: number) {
  const previous = levels.value[depth]?.trigger
  hide(depth)
  previous?.focus({ preventScroll: true })
}

function keyboard(event: KeyboardEvent, depth: number) {
  const row = (event.target as HTMLElement).closest<HTMLButtonElement>('.nav-row')
  if (!row) return
  const scope = event.currentTarget as HTMLElement
  const forward = rtl.value ? 'ArrowLeft' : 'ArrowRight'
  const back = rtl.value ? 'ArrowRight' : 'ArrowLeft'
  if (!narrow.value) {
    if (event.key === forward) {
      event.preventDefault()
      if (row.getAttribute('aria-expanded') === 'false') row.click()
      else row.nextElementSibling?.querySelector('button')?.focus()
    } else if (event.key === back || event.key === 'Escape') {
      const parent = row.closest('.menu-level')?.closest('li')?.querySelector(':scope > .nav-row')
      if (row.getAttribute('aria-expanded') === 'true') row.click()
      else if (parent instanceof HTMLButtonElement) parent.focus()
      else return
      event.preventDefault()
      event.stopPropagation()
    } else focusRow(event, scope, '.nav-row')
    return
  }
  const nodes = depth ? levels.value[depth - 1]?.item.children : props.nodes
  const item = nodes?.find(it => it.key === row.dataset.key)
  if (event.key === forward && item?.children) {
    event.preventDefault()
    open(item, row, depth, true)
  } else if (event.key === 'Escape' || event.key === back) {
    event.preventDefault()
    event.stopPropagation()
    if (depth > 0 || levels.value.length) collapseOne(Math.max(0, depth - 1))
  } else {
    if (['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) hide(depth)
    focusRow(event, scope, '.nav-row')
  }
}

function outside(event: Event) {
  if (!levels.value.length) return
  const el = event.target as HTMLElement
  if (el.closest?.('.group-fly')) return
  if (el.closest?.('.rail-root')) {
    if (event.type === 'focusin' && el.closest('.rail-root') !== levels.value[0]?.trigger) hide()
    return
  }
  hide()
}
function escape(event: KeyboardEvent) {
  if (event.key === 'Escape' && levels.value.length && !event.defaultPrevented) collapseOne(levels.value.length - 1)
}
onMounted(() => {
  document.addEventListener('pointerdown', outside, true)
  document.addEventListener('focusin', outside, true)
  document.addEventListener('keydown', escape)
  window.addEventListener('resize', place)
})
onBeforeUnmount(() => {
  keep()
  document.removeEventListener('pointerdown', outside, true)
  document.removeEventListener('focusin', outside, true)
  document.removeEventListener('keydown', escape)
  window.removeEventListener('resize', place)
})
</script>

<template>
  <component :is="props.mobile ? TDrawer : 'aside'" :class="cn('workspace-sidebar min-w-0', narrow && 'is-rail', dark && 'dark-sidebar')"
    v-bind="props.mobile ? {
      visible: showing, closeBtn: false, footer: false, placement:'left', size: 'min(420px, 94vw)',
      header: false, destroyOnClose: true,
      'onUpdate:visible': (open: boolean) => showing = open, onOpened: showCurrent,
    } : {}">
    <div ref="side" class="sidebar-frame">
      <div class="sidebar-brand">
        <strong v-if="!mobile && !rail" class="text-xs text-muted font-medium">{{ t('workspace.navigation') }}</strong>
        <button v-if="mobile" type="button" :aria-label="t('workspace.navigation')" class="home-logo"
          @click="choose({ key: 'home', path: home ?? '/home', label: t('workspace.navigation'), icon: GridIcon })">
          <BrandLogo v-bind="brand" :compact="narrow" />
        </button>
        <t-button variant="text" class="icon-button sidebar-toggle"
          :aria-label="t(mobile ? 'common.close' : rail ? 'workspace.expand' : 'workspace.collapse')"
          :title="t(mobile ? 'common.close' : rail ? 'workspace.expand' : 'workspace.collapse')"
          @click="mobile ? showing = false : emit('toggle')"><template #icon><component :is="mobile ? Close : rail ? Expand : Fold" /></template></t-button>
      </div>
      <nav class="sidebar-scroll" :aria-label="t('workspace.navigation')" @keydown="keyboard($event, 0)" @scroll="place">
        <MenuTree v-if="!narrow" :nodes="nodes" :path="path" :expanded="expanded" :depth="0" @choose="choose" />
        <template v-else>
          <button v-for="node in nodes" :key="node.key" type="button" class="nav-row rail-root"
            :data-key="node.key" :class="{ active: currentItem(node, path) }" :aria-label="node.label"
            :aria-expanded="node.children ? levels[0]?.item.key === node.key : undefined"
            :aria-haspopup="node.children ? 'true' : undefined" :title="node.label"
            :aria-current="node.path && currentItem(node, path) ? 'page' : undefined"
            @pointermove="track($event, 0)" @pointerenter="hover($event, node, 0)" @pointerleave="defer" @click="activate($event, node, 0)">
            <component :is="node.icon" class="nav-symbol" aria-hidden="true" />
            <MenuBadge :node="node" />
          </button>
        </template>
      </nav>
      <footer v-if="!hideAccount" class="sidebar-foot">
        <button type="button" class="nav-row" :aria-label="account.label" :title="account.label"
          :class="{ active: currentItem(account, path) }" @click="choose(account)">
          <component :is="account.icon" class="nav-symbol" aria-hidden="true" /><span v-if="!narrow">{{ account.label }}</span>
          <span v-else class="rail-hint">{{ account.label }}</span>
        </button>
      </footer>
    </div>
  </component>
  <Teleport to="body">
    <TransitionGroup name="workspace-popup">
      <section v-for="(level,index) in levels" :key="level.item.key" :ref="el => panelRef(el, index)"
        class="group-fly" :aria-label="level.item.label"
        :style="{ left: level.left + 'px', top: level.top + 'px', visibility: level.visible ? 'visible' : 'hidden' }"
        @pointermove="track($event, index + 1)" @pointerenter="keep" @pointerleave="defer" @scroll="place" @keydown="keyboard($event, index + 1)">
        <strong>{{ level.item.label }}</strong>
        <button v-for="node in level.item.children" :key="node.key" class="nav-row" type="button"
          :class="{ active: currentItem(node, path) }" :data-key="node.key"
          :aria-current="node.path && currentItem(node, path) ? 'page' : undefined"
          :aria-expanded="node.children ? levels[index + 1]?.item.key === node.key : undefined"
          @pointerenter="hover($event,node,index + 1)" @click="activate($event,node,index + 1)">
          <component :is="node.icon" class="nav-symbol" aria-hidden="true" /><span :title="node.label">{{ node.label }}</span><MenuBadge :node="node" />
          <ArrowRight v-if="node.children" class="nav-chevron" aria-hidden="true" />
          <i v-else-if="currentItem(node,path)" class="nav-marker" aria-hidden="true" />
        </button>
      </section>
    </TransitionGroup>
  </Teleport>
</template>
