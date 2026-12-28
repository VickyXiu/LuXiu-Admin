<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onDeactivated, ref, shallowRef, watch } from 'vue'
import { ElButton, ElMessage, ElIcon } from 'element-plus'
import { Box, Brush, Collection, CopyDocument, Files, Grid, List, PriceTag, Stamp } from '@element-plus/icons-vue'
import { elementIcon, elementNames } from '../../menu/elementIcons'
import { customIcons } from '../../menu/customIcons'
import { packs, searchIconNames } from '../../menu/offlineIcons'
import OfflineIcon from '../../menu/OfflineIcon.vue'
import ClearableInput from '../../../components/ClearableInput.vue'
import ListPagination from '../../../components/ListPagination.vue'
import { focusRow, positionContextMenu } from '../../../layout/floating'
import { useViewportRoom, mainListHeight } from '../../../hooks/useViewportRoom'
import { useSessionStore } from '../../identity/stores/sessionStore'
import TableEmpty from '../../../components/TableEmpty.vue'
import { t } from '../../localization/messages'

function library(icon: typeof Collection, pack: typeof packs.ri) {
  return { icon, pack, names: () => pack.names.value }
}
const sources = {
  element: { icon:Grid, names:() => elementNames },
  remix: library(Collection, packs.ri),
  tdesign: library(Box, packs.tdesign),
  iconPark: library(Brush, packs['icon-park-outline']),
  antDesign: library(Stamp, packs['ant-design']),
  brand: library(PriceTag, packs['simple-icons']),
  custom: { icon:Files, names:() => [...customIcons.keys()] },
}
const libraries = Object.values(sources)
const groups = { all: { icon:List }, ...sources }
const active = ref<keyof typeof groups>('element')
const keyword = ref('')
const fallback = ref('')
const page = ref(1)
const pageSize = ref(useSessionStore().pagination.defaultSize)
const grid = ref<HTMLElement>()
useViewportRoom(() => grid.value, (element, { room }) => {
  const height = mainListHeight(element, room) ?? Math.max(180, Math.floor(room))
  element.style.height = height + 'px'
})
watch([page, pageSize, keyword, active], () => {
  dismiss()
  fallback.value = ''
  if (grid.value) grid.value.scrollTop = 0
})
// Keep the initial Element Plus view light. Typing (including clearing) restores global search.
watch(keyword, () => { active.value = 'all' })
const required = computed(() => {
  if (active.value === 'all') return Object.values(packs)
  const group = sources[active.value]
  return 'pack' in group ? [group.pack] : []
})
watch(required, list => {
  for (const pack of list) void pack.ensure()
})
const failed = computed(() => required.value.some(pack => pack.failed.value))
const loading = computed(() => required.value.some(pack => !pack.names.value && !pack.failed.value))
watch([keyword, active, pageSize], () => { page.value = 1 })

const allNames = computed(() => {
  const lists = libraries.map(group => group.names() ?? [])
  return [...new Set(lists.flat())]
})
const names = computed(() => active.value === 'all' ? allNames.value : sources[active.value].names() ?? [])
const filtered = computed(() => {
  const query = keyword.value.trim().toLowerCase()
  if (!query) return names.value
  const lists = active.value === 'all' ? libraries.map(group => group.names() ?? []) : [names.value]
  return searchIconNames(query, lists)
})
const visible = computed(() => filtered.value.slice((page.value - 1) * pageSize.value, page.value * pageSize.value))
const menu = ref<HTMLElement>()
const target = shallowRef<{ name: string; button: HTMLElement }>()
let hold: ReturnType<typeof setTimeout> | undefined
function cancelHold() {
  clearTimeout(hold)
  hold = undefined
}
function dismiss(restoreFocus = false) {
  cancelHold()
  const button = target.value?.button
  target.value = undefined
  if (restoreFocus) button?.focus({ preventScroll:true })
}
async function openMenu(name: string, button: HTMLElement, point?: { x:number; y:number }) {
  cancelHold()
  target.value = { name, button }
  await nextTick()
  if (!menu.value || target.value?.button !== button) return
  positionContextMenu(menu.value, button, point)
  menu.value.querySelector('button')?.focus({ preventScroll:true })
}
function contextMenu(name: string, event: MouseEvent | KeyboardEvent) {
  const point = 'clientX' in event && (event.clientX || event.clientY)
    ? { x:event.clientX, y:event.clientY } : undefined
  void openMenu(name, event.currentTarget as HTMLElement, point)
}
function startHold(name: string, event: TouchEvent) {
  cancelHold()
  if (event.touches.length !== 1) return
  const button = event.currentTarget as HTMLElement
  const { clientX:x, clientY:y } = event.touches[0]
  hold = setTimeout(() => openMenu(name, button, { x, y }), 500)
}
function endHold(event: TouchEvent) {
  cancelHold()
  if (target.value?.button === event.currentTarget && event.cancelable) event.preventDefault()
}
watch(target, (item, _, onCleanup) => {
  if (!item) return
  const outside = (event: Event) => {
    if (!menu.value?.contains(event.target as Node)) dismiss()
  }
  const escape = (event: KeyboardEvent) => {
    if (event.key === 'Escape') dismiss(true)
  }
  const close = () => dismiss()
  const controller = new AbortController()
  const { signal } = controller
  document.addEventListener('pointerdown', outside, { capture:true, signal })
  document.addEventListener('focusin', outside, { signal })
  document.addEventListener('keydown', escape, { signal })
  window.addEventListener('resize', close, { signal })
  window.visualViewport?.addEventListener('resize', close, { signal })
  onCleanup(() => controller.abort())
})
onDeactivated(() => dismiss())
onBeforeUnmount(cancelHold)

async function copy(name: string, code = false) {
  if (target.value) dismiss(true)
  const snippet = name.includes(':') ? '<OfflineIcon name="'+name+'" />' : '<'+name+' />'
  const value = code ? '<el-icon>' + snippet + '</el-icon>' : name
  fallback.value = ''
  try {
    await navigator.clipboard.writeText(value)
    ElMessage.success({message:t('common.copied'),grouping:true,duration:1200})
  } catch {
    fallback.value = value
    ElMessage.warning(t('openapi.copyManually'))
  }
}
</script>

<template>
  <header class="page-heading library-heading">
    <h1>{{ t('devtools.icons.title') }}</h1>
    <div class="page-section-tabs" role="tablist" :aria-label="t('devtools.icons.title')">
      <el-button v-for="(group,key) in groups" :key="key" role="tab" text :icon="group.icon"
        :aria-selected="active===key" @click="active=key">
        {{ t('devtools.icons.'+key) }}
        <span v-if="'names' in group && group.names()" class="count">({{ group.names()?.length }})</span>
      </el-button>
    </div>
  </header>
  <section class="panel library">
    <div class="toolbar">
      <ClearableInput v-model="keyword" :placeholder="t('devtools.icons.search')" :aria-label="t('devtools.icons.search')" />
      <span class="muted" aria-live="polite">{{ filtered.length }} / {{ names.length }}</span>
      <small class="copy-hint">{{ t('devtools.icons.copyHint') }}</small>
      <code v-if="fallback">{{ fallback }}</code>
    </div>
    <div ref="grid" class="icon-scroll" @scroll="dismiss()">
      <div v-if="failed" class="toolbar" role="alert">{{ t('devtools.icons.loadFailed') }}</div>
      <div v-else-if="loading" role="status" class="toolbar">{{ t('common.loading') }}</div>
      <TableEmpty v-else-if="active==='custom' && !names.length" :text="t('devtools.icons.customHint')" />
      <div v-else-if="visible.length" :key="active" class="icon-grid">
        <el-button v-for="name in visible" :key="name" aria-haspopup="menu" :aria-expanded="target?.name===name"
          aria-keyshortcuts="Shift+F10 ContextMenu" @click="copy(name)" @contextmenu.prevent="contextMenu(name,$event)"
          @keydown.shift.f10.prevent="contextMenu(name,$event)" @keydown.context-menu.prevent="contextMenu(name,$event)"
          @touchstart.passive="startHold(name,$event)" @touchmove.passive="cancelHold" @touchcancel="cancelHold" @touchend="endHold">
          <el-icon :size="24">
            <OfflineIcon v-if="name.includes(':')" :name="name" />
            <component v-else :is="elementIcon(name)" />
          </el-icon>
          <span>{{ name }}</span>
        </el-button>
      </div>
      <TableEmpty v-else />
    </div>
    <ListPagination jumper :page="page" :size="pageSize" :total="filtered.length"
      @change="page = $event" @size="pageSize = $event" />
  </section>
  <Teleport to="body">
    <Transition name="el-zoom-in-top">
      <div v-if="target" ref="menu" class="workspace-context-menu icon-copy-menu" role="menu"
        :aria-label="t('common.copy') + ' ' + target.name" @keydown.tab="dismiss(true)"
        @keydown="focusRow($event, menu!, 'button')">
        <div class="context-items">
          <el-button text role="menuitem" :icon="CopyDocument" @click="copy(target.name)">{{ t('devtools.icons.name') }}</el-button>
          <el-button text role="menuitem" :icon="CopyDocument" @click="copy(target.name, true)">{{ t('devtools.icons.code') }}</el-button>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.library-heading { container-type:inline-size }
.page-section-tabs { max-width:100% }
.page-section-tabs .el-button { margin:0; height:auto; min-height:32px; padding-inline:7px; white-space:normal }
.count { margin-inline-start:4px; font-variant-numeric:tabular-nums }
@container (max-width: 1380px) {
  .count { display:none }
}
@container (max-width: 1030px) {
  .page-section-tabs { display:grid; grid-template-columns:repeat(4, minmax(0,1fr)); flex:1 1 620px }
  .page-section-tabs .el-button { padding-inline:4px; line-height:1.3 }
}
@container (max-width: 620px) {
  .page-section-tabs { grid-template-columns:repeat(2, minmax(0,1fr)) }
  .page-section-tabs .el-button { font-size:12px; padding:5px 3px; min-height:36px }
  .page-section-tabs :deep(.el-button > span) { min-width:0; overflow-wrap:anywhere }
}
.library .toolbar > .el-input { flex:1 1 180px; max-width:360px }
.copy-hint { color:var(--muted); font-size:13px; line-height:1.5; overflow-wrap:anywhere }
@media (max-width: 720px) {
  .copy-hint { flex-basis:100% }
}
@media (pointer:coarse) {
  .icon-copy-menu .el-button { min-height:42px; font-size:14px }
}
.library code { overflow-wrap:anywhere; user-select:all }
.icon-scroll { overflow:auto; padding:0 var(--panel-inset); overscroll-behavior:contain }
.icon-grid { display:grid; grid-template-columns:repeat(auto-fill,minmax(min(138px,100%),1fr)); gap:10px; padding-block:3px var(--panel-inset) }
.icon-grid button { -webkit-touch-callout:none; user-select:none; width:100%; height:auto; min-height:86px; padding:12px 6px; margin:0; white-space:normal }
.icon-grid :deep(button > span) { display:flex; flex-direction:column; gap:4px; font-size:13px; line-height:1.35; min-width:0; max-width:100%; overflow-wrap:anywhere }
.library :deep(.table-empty) { height:100%; overflow-wrap:anywhere; padding:24px }
</style>
