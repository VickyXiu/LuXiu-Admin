<script setup lang="ts">
import { useClipboard } from '@vueuse/core'
import { Button as TButton, MessagePlugin } from 'tdesign-vue-next'
import { computed, ref, watch } from 'vue'
import { LayersIcon as Box, BrushIcon as Brush, BookIcon as Collection, FileCopyIcon as CopyDocument, FileCopyIcon as Files, ViewModuleIcon as Grid, ViewListIcon as List, TagIcon as PriceTag, SealIcon as Stamp } from 'tdesign-icons-vue-next'
import { menuIcon, iconNames } from '../../../components/icons/iconRegistry'
import { customIcons } from '../../../components/icons/customIcons'
import { packs, searchIconNames } from '../../../components/icons/offlineIcons'
import OfflineIcon from '../../../components/icons/OfflineIcon.vue'
import ClearableInput from '../../../components/ClearableInput.vue'
import ListPagination from '../../../components/ListPagination.vue'
import { useContextMenu } from '../../../hooks/useContextMenu'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import TableEmpty from '../../../components/TableEmpty.vue'
import { t } from '../../configuration/composables/messageStore'

function library(icon: typeof Collection, pack: typeof packs.ri) {
  return { icon, pack, names: () => pack.names.value }
}
const sources = {
  menu: { icon:Grid, names:() => iconNames },
  remix: library(Collection, packs.ri),
  tdesign: library(Box, packs.tdesign),
  iconPark: library(Brush, packs['icon-park-outline']),
  antDesign: library(Stamp, packs['ant-design']),
  brand: library(PriceTag, packs['simple-icons']),
  custom: { icon:Files, names:() => [...customIcons.keys()] },
}
const libraries = Object.values(sources)
const groups = { all: { icon:List }, ...sources }
const active = ref<keyof typeof groups>('menu')
const keyword = ref('')
const fallback = ref('')
const page = ref(1)
const pageSize = ref(useSessionStore().pagination.defaultSize)
const grid = ref<HTMLElement>()
watch([page, pageSize, keyword, active], () => {
  dismiss()
  fallback.value = ''
  if (grid.value) grid.value.scrollTop = 0
})
// Open the local menu catalog first. Typing (including clearing) restores global search.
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
const { popup, tip, target, menuProps, open, dismiss, menuKeys } = useContextMenu(
  grid, '[data-icon]', button => button.dataset.icon,
)
function contextMenu(name: string, event: MouseEvent | KeyboardEvent) {
  open(name, event.currentTarget as HTMLElement, 'clientX' in event ? event : undefined)
}

const { copy:copyText } = useClipboard({ legacy:true })
async function copy(name: string, code = false) {
  if (target.value) dismiss(true)
  const snippet = name.includes(':') ? '<OfflineIcon name="'+name+'" />' : `<component :is="menuIcon('${name}')" />`
  const value = code ? snippet : name
  fallback.value = ''
  try {
    await copyText(value)
    MessagePlugin.success(t('common.copied'), 1200)
  } catch {
    fallback.value = value
    MessagePlugin.warning(t('openapi.copyManually'))
  }
}
</script>

<template>
  <header class="page-heading library-heading">
    <h1>{{ t('devtools.icons.title') }}</h1>
    <div class="page-section-tabs" role="tablist" :aria-label="t('devtools.icons.title')">
      <t-button theme="default" variant="text" v-for="(group,key) in groups" :key="key" role="tab"
        :aria-selected="active===key" @click="active=key"><template #icon><component :is="group.icon" /></template>
        {{ t('devtools.icons.'+key) }}
        <span v-if="'names' in group && group.names()" class="count">({{ group.names()?.length }})</span>
      </t-button>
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
        <t-button class="button-stack" theme="default" variant="outline" v-for="name in visible" :key="name" aria-haspopup="menu" :data-icon="name" :aria-expanded="target===name"
          aria-keyshortcuts="Shift+F10 ContextMenu" @click="copy(name)" @contextmenu.prevent="contextMenu(name,$event)"
          @keydown.shift.f10.prevent="contextMenu(name,$event)" @keydown.context-menu.prevent="contextMenu(name,$event)">
          <template #icon>
            <OfflineIcon class="size-6" v-if="name.includes(':')" :name="name" />
            <component v-else class="size-6" :is="menuIcon(name)" />
          </template>
          <span>{{ name }}</span>
        </t-button>
      </div>
      <TableEmpty v-else />
    </div>
    <ListPagination jumper :page="page" :size="pageSize" :total="filtered.length"
      @change="page = $event" @size="pageSize = $event" />
  </section>
  <Teleport to="body">
    <Transition name="workspace-popup">
      <div v-if="target" ref="popup" v-bind="menuProps" class="workspace-context-menu icon-copy-menu" role="menu"
        :aria-label="t('common.copy') + ' ' + target" @keydown="menuKeys">
        <i ref="tip" class="context-tip" aria-hidden="true" />
        <div class="context-items">
          <t-button theme="default" variant="text" role="menuitem" @click="copy(target)"><template #icon><CopyDocument /></template>{{ t('devtools.icons.name') }}</t-button>
          <t-button theme="default" variant="text" role="menuitem" @click="copy(target, true)"><template #icon><CopyDocument /></template>{{ t('devtools.icons.code') }}</t-button>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.library-heading { container-type:inline-size }
.page-section-tabs { max-width:100% }
.page-section-tabs .t-button { margin:0; height:auto; min-height:32px; padding-inline:8px; white-space:normal }
.count { font-variant-numeric:tabular-nums }
@container (max-width: 1380px) {
  .count { display:none }
}
@container (max-width: 1030px) {
  .page-section-tabs { display:grid; grid-template-columns:repeat(4, minmax(0,1fr)); flex:1 1 620px }
  .page-section-tabs .t-button { padding-inline:4px; line-height:1.3 }
}
@container (max-width: 620px) {
  .page-section-tabs { grid-template-columns:repeat(2, minmax(0,1fr)) }
  .page-section-tabs .t-button { font-size:12px; padding:4px 4px; min-height:36px }
  .page-section-tabs :deep(.t-button > span) { min-width:0; overflow-wrap:anywhere }
}
.library .toolbar > .t-input__wrap { flex:1 1 180px; max-width:360px }
.copy-hint { color:var(--muted); font-size:13px; line-height:1.5; overflow-wrap:anywhere }
@media (max-width: 720px) {
  .copy-hint { flex-basis:100% }
}
@media (pointer:coarse) {
  .icon-copy-menu .t-button { min-height:44px; font-size:14px }
}
.library code { overflow-wrap:anywhere; user-select:all }
.icon-scroll { overflow:auto; padding:0 var(--panel-inset); overscroll-behavior:contain }
.icon-grid { display:grid; grid-template-columns:repeat(auto-fill,minmax(min(138px,100%),1fr)); gap:12px; padding-block:4px var(--panel-inset) }
.icon-grid button { -webkit-touch-callout:none; user-select:none; width:100%; height:auto; min-width:0; min-height:88px; padding:12px 8px; margin:0; white-space:normal }
.icon-grid :deep(.t-button__text) { text-align:center; white-space:normal; font-size:13px; line-height:1.35; min-width:0; max-width:100%; overflow-wrap:anywhere }
.library :deep(.table-empty) { height:100%; overflow-wrap:anywhere; padding:24px }
</style>
