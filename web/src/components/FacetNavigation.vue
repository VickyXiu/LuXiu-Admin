<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import TableEmpty from './TableEmpty.vue'
import ClearableInput from './ClearableInput.vue'
import { PageDialog } from './PageOverlays'
import { computed, nextTick, onActivated, onDeactivated, ref, watch } from 'vue'
import { ChevronRightIcon as ArrowRight, CloseIcon as Close, LayersIcon as AllItems, FolderIcon as Folder, FolderOpenIcon as FolderOpened, ViewListIcon as List, SearchIcon as Search } from 'tdesign-icons-vue-next'
import { localeState, t } from '../modules/localization/locale'
import { useMediaQuery } from '@vueuse/core'
import { useViewportRoom, viewportRoom } from '../hooks/useViewportRoom'
import { focusRow } from '../layout/floating'
import TreeExpansionActions from './TreeExpansionActions.vue'
import { branchKeys, facetPath, filterBranches, flattenFacets, toggleBranch, useTreeExpansion, type FacetNode } from './facetTree'

const props = defineProps<{
  nodes: FacetNode[]
  title: string
  modelValue: string
  all?: string
  placeholder?: string
  selectedName?: string
  scope?: string
  remote?: boolean
  paginated?: boolean
  loading?: boolean
  startCollapsed?: boolean
  hideSearch?: boolean
}>()
const emit = defineEmits<{ choose: [id: string] }>()
const search = defineModel<string>('search', { default: '' })
const mobile = useMediaQuery('(max-width: 1030px)')
const showing = ref(false)
const box = ref<HTMLElement>()
const scroller = ref<HTMLElement>()
const query = computed(() => props.remote ? '' : search.value.trim().toLocaleLowerCase())
const filtered = computed(() => query.value
  ? filterBranches(props.nodes, node => [node.name, node.caption, node.search].join(' ').toLocaleLowerCase().includes(query.value))
  : props.nodes)
const parents = computed(() => branchKeys(filtered.value, node => node.id))
const { expanded, active } = useTreeExpansion(query, parents)
// 仅对主动折展应用高度过渡。接口整批装入、切换分组和检索时直接呈现稳定行高。
const animateRows = ref(false)
function expandBranches(next:Set<string> | string) {
  animateRows.value = true
  if (typeof next === 'string') toggleBranch(active.value,next)
  else active.value = next
  void nextTick(() => { animateRows.value = false })
}
const path = computed(() => facetPath(props.nodes, props.modelValue))
const label = computed(() => [props.scope, path.value.at(-1)?.name ?? props.selectedName ?? (props.scope ? '' : props.all ?? props.title)].filter(Boolean).join(' · '))
const rows = computed(() => flattenFacets(filtered.value, active.value))
const ancestors = computed(() => new Set(path.value.slice(0,-1).map(node => node.id)))
const height = ref<number>()
function fit({ room, capacity }: ReturnType<typeof viewportRoom>) {
  if (mobile.value) return
  // 分页目录要容纳搜索、至少一行及页脚。保留亚像素，避免取整使页面多出 1px 滚动。
  height.value = props.paginated ? Math.max(240, room) : Math.round(room > 180 ? room : Math.max(180, capacity * .62))
}
const measure = useViewportRoom(() => box.value, (_, space) => fit(space))
const boxStyle = computed(() => {
  if (mobile.value || !height.value) return
  return { [props.paginated ? 'height' : 'maxHeight']: height.value + 'px' }
})
// 首次插入、重新激活和标题补齐时，在绘制前定位分页器，不等下一帧的尺寸观察。
function positionPager() {
  const el = box.value
  if (props.paginated && !mobile.value && el?.isConnected && el.getClientRects().length) fit(viewportRoom(el))
}
watch([box, mobile, () => props.selectedName], positionPager, { flush: 'post' })
onActivated(positionPager)
onDeactivated(() => { showing.value = false })
watch(mobile, () => { showing.value = false; void nextTick(measure) })
function reveal() {
  void nextTick(() => {
    const root = scroller.value
    const selected = root?.querySelector<HTMLElement>('[aria-selected=true]')
    if (!selected || !root) return
    const box = root.getBoundingClientRect()
    const pos = selected.getBoundingClientRect()
    if (pos.top < box.top || pos.bottom > box.bottom) root.scrollTop += pos.top - box.top - 16
  })
}
watch(path, nodes => {
  nodes.slice(0,-1).forEach(node => expanded.value.add(node.id))
  reveal()
}, { immediate: true })
// 首批目录只展开一个根分组。刷新数据不反复打开用户已经合上的分组。
let initialized = false
watch(parents, keys => {
  if (!keys.length || query.value) return
  if (!initialized && !props.startCollapsed && !expanded.value.size) expanded.value.add(keys[0])
  initialized = true
}, { immediate: true })
function choose(id: string) {
  if (!id && !props.remote) search.value = ''
  emit('choose', id)
  if (props.scope !== undefined && (!id || props.nodes.some(node => node.id === id && node.children?.length))) {
    if (id && !active.value.has(id)) expandBranches(id)
  } else showing.value = false
}
function keydown(event: KeyboardEvent) {
  const target = (event.target as HTMLElement).closest<HTMLElement>('[role=treeitem]')
  if (!target || !scroller.value) return
  const index = rows.value.findIndex(row => row.node.id === target.dataset.id)
  const entry = rows.value[index]
  const rtl = localeState.direction === 'rtl'
  if (entry && event.key === (rtl ? 'ArrowLeft' : 'ArrowRight')) {
    event.preventDefault()
    if (!entry.node.children?.length) return
    if (!entry.open) expandBranches(entry.node.id)
    else target.parentElement?.nextElementSibling?.querySelector<HTMLButtonElement>('[role=treeitem]')?.focus()
  } else if (entry && event.key === (rtl ? 'ArrowRight' : 'ArrowLeft')) {
    event.preventDefault()
    if (entry.open && entry.node.children?.length) expandBranches(entry.node.id)
    else if (entry.parent) Array.from(scroller.value.querySelectorAll<HTMLElement>('[role=treeitem]'))
      .find(el => el.dataset.id === entry.parent)?.focus()
  } else focusRow(event, scroller.value, '[role=treeitem]:not(:disabled)')
}
</script>

<template>
  <t-button theme="default" variant="outline" v-if="mobile" class="facet-open" :aria-expanded="showing"
    :aria-label="t('facet.choose',{title}) + ' · ' + label" @click="showing = true"><template #icon><List /></template>
    <span>{{ title }}</span><b>{{ label }}</b><ArrowRight aria-hidden="true" />
  </t-button>
  <component :is="mobile ? PageDialog : 'aside'" :class="mobile ? 'facet-dialog' : 'facet-aside'"
    v-bind="mobile ? {
      modelValue: showing, showClose: false, appendToBody: true, title, width: 'min(460px, 94vw)',
      'onUpdate:modelValue': (v: boolean) => showing = v, onOpened: reveal,
    } : {}">
    <section ref="box" class="facet-box" :class="{ 'facet-paged': paginated }" :style="boxStyle">
      <header>
        <h2>{{ title }}</h2>
        <TreeExpansionActions :model-value="active" @update:model-value="expandBranches" :branches="parents" />
        <t-button theme="default" variant="text" v-if="mobile" class="icon-button" :aria-label="t('common.close')" @click="showing = false"><template #icon><Close /></template></t-button>
      </header>
      <div v-if="!hideSearch" class="facet-search">
        <ClearableInput v-model="search" :prefix-icon="Search" :aria-label="placeholder || t('facet.search',{title})"
          :placeholder="placeholder || t('facet.search',{title})" />
      </div>
      <t-button theme="default" variant="outline" v-if="scope !== undefined" class="facet-scope" :disabled="!scope"
        :aria-label="scope ? t('facet.clearScope', {scope, all}) : all" @click="choose('')"><template #icon><AllItems /></template>
        <span>{{ scope || all }}</span>
        <span v-if="scope" class="facet-reset">{{ all }} <Close aria-hidden="true" /></span>
      </t-button>
      <div ref="scroller" class="facet-scroll" role="tree" :aria-label="title" :aria-busy="loading" @keydown="keydown">
        <div v-if="all && scope === undefined" class="facet-line" :class="{ current: !modelValue }">
          <button type="button" data-id="" role="treeitem" :aria-level="1" :aria-selected="!modelValue" @click="choose('')">
            <AllItems aria-hidden="true" />{{ all }}
          </button>
        </div>
        <TransitionGroup name="tree-row" :css="animateRows">
          <div class="facet-line" v-for="row in rows" :key="row.node.id"
            :style="{ '--level': row.level - 1 }"
            :class="{ current: modelValue === row.node.id, ancestor: ancestors.has(row.node.id) }">
            <button v-if="row.node.children?.length" type="button" class="facet-disclose" :aria-expanded="row.open"
              :aria-label="t('facet.toggle',{name:row.node.name})" @click="expandBranches(row.node.id)">
              <ArrowRight aria-hidden="true" />
            </button>
            <button type="button" role="treeitem" :aria-level="row.level" :data-id="row.node.id"
              :aria-selected="modelValue === row.node.id" :disabled="row.node.disabled"
              :aria-expanded="row.node.children?.length ? row.open : undefined" @click="choose(row.node.id)">
              <component v-if="!row.node.children?.length" :is="modelValue === row.node.id ? FolderOpened : Folder" aria-hidden="true" />
              <span>{{ row.node.name }}<small v-if="row.node.caption">{{ row.node.caption }}</small></span>
              <small v-if="row.node.count !== undefined" class="facet-count">{{ row.node.count }}</small>
            </button>
          </div>
        </TransitionGroup>
        <TableEmpty v-if="!rows.length && !loading" />
      </div>
      <footer v-if="$slots.footer"><slot name="footer" /></footer>
    </section>
  </component>
</template>

<style scoped>
.facet-box, .facet-open {
  background: var(--panel);
  border-radius: var(--radius);
  border: 1px solid var(--border);
  color: var(--text);
  min-width: 0;
  display: flex;
}
.facet-box { flex-direction: column; padding: 0 12px 12px; }
.facet-box header { padding: 8px 4px; display: flex; flex-wrap: wrap; align-items: center; gap: 8px; flex: none; }
.facet-box h2 { font-size: 16px; margin-inline-end: auto; }
.facet-box header .tree-expansion { order: 1; }
.facet-open, .facet-scope { height: auto; }
.facet-open :deep(.t-button__text), .facet-scope :deep(.t-button__text) { flex: 1; min-width: 0; gap: 4px; white-space: normal; }
.facet-dialog .facet-box header .tree-expansion { order: 0; }
.facet-scope { display: flex; align-items: center; text-align: start; font-size: 13px; padding: 8px;
  border-radius: 8px; background: var(--tint); color: var(--accent); margin-block-end: 4px; overflow-wrap: anywhere; }
.facet-scope:disabled { background: var(--sub); color: var(--muted); cursor: default; }
.facet-scope svg { flex: none; width: 16px; height: 16px; }
.facet-reset { display: inline-flex; align-items: center; gap: 4px; font-size: 12px; margin-inline-start: auto; flex-shrink: 0; }
.facet-scope:hover:enabled .facet-reset { text-decoration: underline; }
.facet-search { padding: 0 0 8px; }
.facet-scroll { overflow: auto; min-height: 0; scroll-padding-block: 8px; }
.facet-paged .facet-scroll { flex: 1 1 0; }
.facet-paged :deep(.pager.compact) { padding-inline: 4px; }
.facet-paged :deep(.pager.compact .t-pagination) { margin-inline: auto 0; }
.facet-scroll p { padding: 12px 8px; font-size: 13px; }
.facet-line {
  border-radius: 8px;
  display: flex;
  align-items: center;
  padding-inline-start: min(36%, calc(4px + 16px * var(--level,0)));
  margin-block-start: 4px;
}
.facet-line:hover { background: var(--hover); }
.facet-line:is(:hover,.current) small { color: var(--muted); }
.facet-line.current { background: var(--tint); color: var(--accent); font-weight: 600; }
.facet-line.ancestor { color: var(--accent); }
.facet-line button { min-height: 36px; line-height: 1.38; display: flex; align-items: center; gap: 4px; font-size: 14px; text-align: start; overflow-wrap: anywhere; border-radius: 8px; }
.facet-line button:focus-visible { outline-offset: -2px; }
.facet-line [role=treeitem] { padding: 4px 8px 4px 4px; min-width: 0; flex: 1; }
.facet-line button span { min-width: 0; }
.facet-line small { display: block; line-height: 1.35; color: var(--quiet); font-weight: 400; font-size: 11px; }
.facet-count { flex: none; margin-inline-start: auto; white-space: nowrap; font-variant-numeric: tabular-nums; }
.facet-line svg, .facet-open svg { flex: none; width: 16px; height: 16px; }
.facet-line .facet-disclose { flex: none; width: 24px; justify-content: center; }
.facet-disclose svg { width: 13px; height: 13px; }
[dir='rtl'] .facet-disclose svg { transform: rotate(180deg); }
.facet-disclose svg { transition:transform var(--motion-fold) var(--ease-standard) }
.facet-disclose[aria-expanded=true] svg { transform: rotate(90deg); }
.facet-box footer { flex: none; margin-top: 8px; border-top: 1px solid var(--hair); }
.facet-open { width: 100%; align-items: center; min-height: 44px; padding: 8px 12px; }
.facet-open b { color: var(--accent); margin-inline-start: auto; overflow-wrap: anywhere; }
:global(.facet-dialog .t-dialog__header) { display: none; }
:global(.facet-dialog .t-dialog__body) { padding: 0; }
.facet-dialog .facet-box { max-height: min(72dvh, 660px); border: none; background: transparent; }
.facet-dialog .facet-paged { height: min(72dvh, 660px); }
.facet-dialog .facet-line button { min-height: 44px; }
.facet-dialog .facet-line .facet-disclose { min-width: 36px; }
</style>
