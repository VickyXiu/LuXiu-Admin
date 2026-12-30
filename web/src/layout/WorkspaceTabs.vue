<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { useMotionDisabled } from '../appearance/motion'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue'
import { ChevronDownIcon as ArrowDown, ChevronLeftIcon as ArrowLeft, ChevronRightIcon as ArrowRight, ArrowLeftIcon as Back, FullscreenIcon as FullScreen, FullscreenExitIcon as ScaleToOriginal, StarIcon as Star, StarFilledIcon as StarFilled, CloseIcon as Close, FileCopyIcon as CopyDocument, AppIcon, RefreshIcon as RefreshRight, ArrowRightIcon as Right, LogoutIcon as SwitchButton } from 'tdesign-icons-vue-next'
import { t, localeState } from '../modules/localization/locale'
import { isPinned, tabDirty, tabLabel, targetTabs, type TabAction, type WorkspaceTab } from './useWorkspaceTabs'
import { focusRow, positionContextMenu } from './floating'

const props = defineProps<{ tabs: WorkspaceTab[]; active?: WorkspaceTab; maximized?: boolean }>()
const emit = defineEmits<{ select: [path: string]; act: [action: TabAction, tab: WorkspaceTab] }>()
const bar = ref<HTMLElement>()
const strip = ref<HTMLElement>()
const track = ref<HTMLElement>()
const motionDisabled = useMotionDisabled()
const overflowing = ref(false)
const canScrollPrev = ref(false)
const canScrollNext = ref(false)
const clippedIndex = ref(-1)
const overview = ref<HTMLElement>()
const overviewButton = ref<InstanceType<typeof TButton>>()
const listing = ref(false)
let observer: ResizeObserver | undefined
const popup = ref<HTMLElement>()
const anchor = shallowRef<HTMLElement>()
const target = shallowRef<WorkspaceTab>()
const rtl = computed(() => localeState.direction === 'rtl')
const actions = computed(() => {
  const tab = target.value ?? props.active
  const pinned = tab && isPinned(tab)
  const disabled = (action: TabAction) => !tab || !targetTabs(props.tabs, tab, action).length
  return [
    { id: 'refresh', title: t('common.refresh'), icon: RefreshRight },
    { id: 'pin', title: t(pinned ? 'workspace.unpin' : 'workspace.pin'),
      icon: pinned ? StarFilled : Star, disabled: tab?.route.path === '/home' },
    { id: 'maximize', title: t(props.maximized ? 'workspace.restore' : 'workspace.maximize'),
      icon: props.maximized ? ScaleToOriginal : FullScreen },
    { id: 'single', title: t('common.close'), icon: Close, disabled: disabled('single') },
    { id: 'left', title: t('workspace.previous'), icon: Back, disabled: disabled(rtl.value ? 'right' : 'left') },
    { id: 'right', title: t('workspace.following'), icon: Right, disabled: disabled(rtl.value ? 'left' : 'right') },
    { id: 'others', title: t('workspace.others'), icon: CopyDocument, disabled: disabled('others') },
    { id: 'all', title: t('workspace.all'), icon: SwitchButton, disabled: disabled('all') },
  ] as const
})

const batchActions = computed(() => actions.value.filter(item => ['refresh', 'others', 'all'].includes(item.id)))

function dismiss(refocus = false) {
  target.value = undefined
  if (refocus) anchor.value?.focus({ preventScroll: true })
  anchor.value = undefined
}

function updateEdges() {
  const el = strip.value
  if (!el) return
  const offset = rtl.value ? -el.scrollLeft : el.scrollLeft
  canScrollPrev.value = offset > 1
  canScrollNext.value = el.scrollWidth - el.clientWidth - offset > 1
  // 起始边只剩半张标签时隐藏尾部操作，避免露出孤立的关闭按钮。
  const edge = el.getBoundingClientRect()
  clippedIndex.value = canScrollPrev.value && track.value
    ? Array.from(track.value.querySelectorAll('.sheet:not([inert])')).findIndex(child => {
        const box = child.getBoundingClientRect()
        return rtl.value ? box.left < edge.right && box.right > edge.right : box.left < edge.left && box.right > edge.left
      }) : -1
}

function slide(direction: number) {
  const el = strip.value
  if (!el) return
  el.scrollBy({ left: direction * (rtl.value ? -1 : 1) * el.clientWidth * .7, behavior: motionDisabled.value ? 'instant' : 'smooth' })
}

function spotlight() {
  const el = strip.value
  const active = el?.querySelector<HTMLElement>('.sheet.chosen:not([inert])')
  if (el && active && !target.value) {
    const bounds = el.getBoundingClientRect()
    const box = active.getBoundingClientRect()
    const left = Math.min(0, box.left - bounds.left - 12) || Math.max(0, box.right - bounds.right + 12)
    if (left) el.scrollBy?.({ left, behavior: 'instant' })
  }
  updateEdges()
}

function measure() {
  if (!bar.value || !track.value) return
  // 以箭头出现前的可用宽度判断，避免临界宽度下控件反复出现。
  overflowing.value = track.value.offsetWidth > bar.value.clientWidth + 1
  if (props.tabs.length < 2) listing.value = false
  void nextTick(spotlight)
}
watch(() => props.active?.serial, () => { dismiss(); listing.value = false; measure() }, { flush:'post' })
watch(() => props.tabs.length, () => {
  if (target.value && !props.tabs.includes(target.value)) dismiss()
  measure()
}, { flush:'post' })

function toggleOverview() {
  listing.value = !listing.value
  if (listing.value) void nextTick(() => overview.value?.querySelector<HTMLButtonElement>('[aria-current=page]')?.focus())
}
function closeOverview() {
  listing.value = false
  overviewButton.value?.$el?.focus({ preventScroll:true })
}
function pick(tab: WorkspaceTab, action?: TabAction) {
  closeOverview()
  if (action) emit('act', action, tab)
  else {
    emit('select', tab.route.path)
    if (tab === props.active) spotlight()
  }
}

function open(tab: WorkspaceTab, el: HTMLElement, pointer?: { x: number; y: number }) {
  listing.value = false
  const source = el.querySelector<HTMLElement>('.sheet-name') ?? el
  anchor.value = source
  target.value = tab
  void nextTick(() => {
    if (!popup.value || target.value !== tab) return
    positionContextMenu(popup.value, source, pointer)
    popup.value.querySelector<HTMLButtonElement>('button:enabled')?.focus({ preventScroll: true })
  })
}

// 触屏长按与右键共用菜单。滑动浏览页签时取消计时，长按松手不切页。
let hold: ReturnType<typeof setTimeout> | undefined
function cancelHold() {
  clearTimeout(hold)
  hold = undefined
}
function startHold(tab: WorkspaceTab, event: TouchEvent) {
  cancelHold()
  const touch = event.touches[0]
  if (!touch || event.touches.length !== 1) return
  const source = event.currentTarget as HTMLElement
  hold = setTimeout(() => {
    if (props.tabs.includes(tab)) open(tab, source, { x: touch.clientX, y: touch.clientY })
  }, 500)
}
function endHold(tab: WorkspaceTab, event: TouchEvent) {
  cancelHold()
  if (target.value === tab && event.cancelable) event.preventDefault()
}
function contextMenu(tab: WorkspaceTab, event: MouseEvent) {
  cancelHold()
  const point = event.clientX || event.clientY ? { x: event.clientX, y: event.clientY } : undefined
  open(tab, event.currentTarget as HTMLElement, point)
}

function perform(action: TabAction) {
  const item = target.value
  dismiss(true)
  if (item) {
    const physical = rtl.value && (action === 'left' || action === 'right') ? (action === 'left' ? 'right' : 'left') : action
    emit('act', physical, item)
  }
}

function handleKeys(e: KeyboardEvent, tab: WorkspaceTab) {
  if ((e.shiftKey && e.key === 'F10') || e.key === 'ContextMenu') {
    e.preventDefault()
    open(tab, e.currentTarget as HTMLElement)
    return
  }
  if (e.key === 'Delete' && !isPinned(tab)) {
    e.preventDefault()
    emit('act', 'single', tab)
    return
  }
  const at = props.tabs.indexOf(tab)
  const next = rtl.value ? -1 : 1
  const index: Record<string, number> = { ArrowLeft: at - next, ArrowRight: at + next, Home: 0, End: props.tabs.length - 1 }
  if (!Object.hasOwn(index, e.key)) return
  e.preventDefault()
  const i = (index[e.key]! + props.tabs.length) % props.tabs.length
  strip.value?.querySelectorAll<HTMLButtonElement>('.sheet:not([inert]) > .sheet-name')[i]?.focus()
}
function menuKeys(e: KeyboardEvent) {
  if (e.key === 'Escape' || e.key === 'Tab') {
    if (e.key === 'Escape') {
      e.preventDefault()
      e.stopPropagation()
    }
    dismiss(true)
  } else if (popup.value) focusRow(e, popup.value, 'button:not(:disabled)')
}
function outside(e: Event) {
  const element = e.target as HTMLElement
  if (listing.value && !overview.value?.contains(element) && !overviewButton.value?.$el?.contains(element)) listing.value = false
  if (target.value && !popup.value?.contains(element)) dismiss()
}
function resize() { dismiss(); measure() }
function wheel(event: WheelEvent) {
  const el = strip.value
  if (!el || !event.deltaY || event.deltaX || event.ctrlKey || el.scrollWidth <= el.clientWidth) return
  event.preventDefault()
  el.scrollLeft += (rtl.value ? -1 : 1) * event.deltaY
}

onMounted(() => {
  if (typeof ResizeObserver !== 'undefined') {
    observer = new ResizeObserver(measure)
    for (const element of [bar.value, strip.value, track.value]) if (element) observer.observe(element)
  }
  measure()
  document.addEventListener('pointerdown', outside, true)
  document.addEventListener('click', outside, true)
  document.addEventListener('focusin', outside)
  window.addEventListener('resize', resize)
  window.visualViewport?.addEventListener('resize', resize)
})
onBeforeUnmount(() => {
  observer?.disconnect()
  cancelHold()
  document.removeEventListener('pointerdown', outside, true)
  document.removeEventListener('click', outside, true)
  document.removeEventListener('focusin', outside)
  window.removeEventListener('resize', resize)
  window.visualViewport?.removeEventListener('resize', resize)
})
</script>

<template>
  <nav class="page-tabs" :aria-label="t('workspace.tabs')">
    <div ref="bar" class="tab-window">
      <t-button variant="text" v-if="overflowing" class="tab-control tab-prev" :disabled="!canScrollPrev"
        :aria-label="t('workspace.scrollPrevious')" :title="t('workspace.scrollPrevious')" @click="slide(-1)"><template #icon><component :is="rtl ? ArrowRight : ArrowLeft" /></template></t-button>
      <div ref="strip" class="sheet-strip" :class="{ 'fade-start': canScrollPrev, 'fade-end': canScrollNext }" @wheel="wheel" @scroll="updateEdges">
        <div ref="track" class="sheet-track">
          <TransitionGroup name="workspace-tab" :css="!motionDisabled"
            @before-leave="$event.setAttribute('inert', '')" @after-leave="measure">
            <div v-for="(tab, index) in tabs" :key="tab.route.path" class="sheet" :class="{ chosen: tab === active, clipped: index === clippedIndex }"
              :aria-current="tab === active ? 'page' : undefined" @contextmenu.prevent.stop="contextMenu(tab,$event)" @keydown="handleKeys($event,tab)">
              <button type="button" class="sheet-name" :title="tabLabel(tab.route, tab.menu)"
                aria-keyshortcuts="Shift+F10 ContextMenu" aria-haspopup="menu" @touchstart.passive="startHold(tab,$event)"
                @touchmove.passive="cancelHold" @touchcancel="cancelHold" @touchend="endHold(tab,$event)"
                :aria-current="tab === active ? 'page' : undefined" @click="emit('select',tab.route.path)">
                <component :is="tab.menu?.icon || tab.route.meta.navigationIcon || AppIcon" aria-hidden="true" />
                <span>{{ tabLabel(tab.route, tab.menu) }}</span>
                <i v-if="tabDirty(tab)" class="edit-flag" :title="t('workspace.editing')" :aria-label="t('workspace.editing')" />
              </button>
              <button v-if="tab === active" type="button" class="sheet-refresh" :title="t('common.refresh')"
                :aria-label="t('common.refresh')" @click.stop="emit('act','refresh',tab)">
                <RefreshRight aria-hidden="true" />
              </button>
              <StarFilled v-if="isPinned(tab)" class="sheet-pin" :aria-label="t('space.affixTab')" />
              <button v-else type="button" class="sheet-x" :aria-label="t('workspace.closeTab',{title:tabLabel(tab.route, tab.menu)})"
                @click="emit('act','single',tab)"><Close aria-hidden="true" /></button>
            </div>
          </TransitionGroup>
        </div>
      </div>
      <t-button variant="text" v-if="overflowing" class="tab-control tab-next" :disabled="!canScrollNext"
        :aria-label="t('workspace.scrollNext')" :title="t('workspace.scrollNext')" @click="slide(1)"><template #icon><component :is="rtl ? ArrowLeft : ArrowRight" /></template></t-button>
    </div>
    <t-button v-if="maximized && active" variant="text" class="tab-control"
      :title="t('workspace.restore')" :aria-label="t('workspace.restore')" @click="emit('act','maximize', active)"><template #icon><component :is="ScaleToOriginal" /></template></t-button>
    <template v-if="tabs.length > 1">
      <t-button variant="text" ref="overviewButton" class="tab-control tab-more" :aria-expanded="listing"
        :aria-label="t('workspace.openTabs',{count:tabs.length})" :title="t('workspace.openTabs',{count:tabs.length})"
        @click="toggleOverview" @keydown.esc="closeOverview"><template #icon><component :is="ArrowDown" /></template></t-button>
      <Transition name="workspace-popup">
        <div v-if="listing" ref="overview" class="tabs-overview" @keydown.esc.stop.prevent="closeOverview"
          @keydown="focusRow($event, overview!, 'button:enabled')">
          <strong>{{ t('workspace.openTabs',{count:tabs.length}) }}</strong>
          <div class="tabs-list">
            <div v-for="tab in tabs" :key="tab.serial" class="tab-entry" :class="{chosen: tab === active}">
              <button class="tab-pick" type="button" :aria-current="tab === active ? 'page' : undefined"
                :title="tabLabel(tab.route,tab.menu)" @click="pick(tab)">
                <component :is="tab.menu?.icon || tab.route.meta.navigationIcon || AppIcon" aria-hidden="true" />
                <span>{{ tabLabel(tab.route,tab.menu) }}</span>
                <i v-if="tabDirty(tab)" class="edit-flag" :aria-label="t('workspace.editing')" :title="t('workspace.editing')" />
              </button>
              <t-button v-if="!isPinned(tab)" variant="text" class="tab-control" :aria-label="t('workspace.closeTab',{title:tabLabel(tab.route,tab.menu)})"
                @click="pick(tab,'single')"><template #icon><component :is="Close" /></template></t-button>
            </div>
          </div>
          <div v-if="active" class="tab-batch">
            <t-button variant="text" v-for="item in batchActions" :key="item.id"
              :data-action="item.id" :disabled="'disabled' in item && item.disabled" @click="pick(active,item.id)"><template #icon><component :is="item.icon" /></template>{{ item.title }}</t-button>
          </div>
        </div>
      </Transition>
    </template>
  </nav>
  <Teleport to="body">
    <Transition name="workspace-popup">
      <div v-if="target" ref="popup" role="menu" class="workspace-context-menu tab-context-menu" :aria-label="t('workspace.options')" @keydown="menuKeys">
        <div class="context-items">
          <t-button variant="text" v-for="item in actions" :key="item.id" role="menuitem"
            :data-action="item.id" :disabled="'disabled' in item && item.disabled" @click="perform(item.id)"><template #icon><component :is="item.icon" /></template>{{ item.title }}</t-button>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>
