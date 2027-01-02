<script setup lang="ts">
import { Button as TButton, Tree as TTree, type TreeNodeModel } from 'tdesign-vue-next'
import TableEmpty from './TableEmpty.vue'
import CodeSegments from './CodeSegments.vue'
import ClearableInput from './ClearableInput.vue'
import { PageDialog } from './PageOverlays'
import { computed, nextTick, onDeactivated, ref, watch } from 'vue'
import { ChevronRightIcon as ArrowRight, CloseIcon as Close, LayersIcon as AllItems, FolderIcon as Folder, FolderOpenIcon as FolderOpened, ViewListIcon as List, SearchIcon as Search } from 'tdesign-icons-vue-next'
import { localeState, t } from '../modules/configuration/composables/localeStore'
import { useMediaQuery } from '@vueuse/core'
import { useListFocus } from '../hooks/useListFocus'
import { matchesPinyin } from '../utils/pinyin'
import TreeExpansionActions from './TreeExpansionActions.vue'
import { branchKeys, useTreeExpansion } from './treeExpansion'

export type FacetNode = {
  id: string
  name: string
  children?: FacetNode[]
  caption?: string
  search?: string
  keywords?: string[]
  count?: number
  disabled?: boolean
}

function facetPath(nodes: FacetNode[], id: string): FacetNode[] {
  for (const node of nodes) {
    if (node.id === id) return [node]
    const path = facetPath(node.children ?? [], id)
    if (path.length) return [node, ...path]
  }
  return []
}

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
const scroller = ref<HTMLElement>()
const query = computed(() => props.remote ? '' : search.value.trim().toLocaleLowerCase())
const focusRow = useListFocus()
const filter = computed(() => {
  const term = query.value
  if (!term) return
  // 同一轮检索只解析一次跨表复用的列注释。
  const matches = new Map<string, boolean>()
  function keywordMatches(keyword: string) {
    if (!matches.has(keyword)) matches.set(keyword, matchesPinyin(keyword, term, 'keyword'))
    return matches.get(keyword)
  }
  return ({ data }: TreeNodeModel) =>
    matchesPinyin([data.name, data.caption, data.search].join(' '), term)
    || !!data.keywords?.some(keywordMatches)
})
const parents = computed(() => branchKeys(props.nodes, node => node.id))
const { expanded, active } = useTreeExpansion(query, parents)
const expandedKeys = computed(() => [...active.value])
const path = computed(() => facetPath(props.nodes, props.modelValue))
const label = computed(() => [props.scope, path.value.at(-1)?.name ?? props.selectedName ?? (props.scope ? '' : props.all ?? props.title)].filter(Boolean).join(' · '))
const ancestors = computed(() => new Set(path.value.slice(0,-1).map(node => node.id)))
onDeactivated(() => { showing.value = false })
watch(mobile, () => { showing.value = false })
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
    if (id) active.value.add(id)
  } else showing.value = false
}
// TDesign 负责节点关系和展开，键盘与鼠标复用同一组节点操作。
function navigate(event: KeyboardEvent, node: TreeNodeModel) {
  const open = event.key === (localeState.direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight')
  if (!node.isLeaf() && node.expanded !== open) {
    if (open) active.value.add(node.data.id)
    else active.value.delete(node.data.id)
    return
  }
  const children = open && node.getChildren(false)
  const target = open ? Array.isArray(children) && children[0] : node.getParent()
  if (target) Array.from(scroller.value?.querySelectorAll<HTMLElement>('[data-id]') ?? [])
    .find(button => button.dataset.id === String(target.value))?.focus()
}
</script>

<template>
  <t-button theme="default" variant="outline" v-if="mobile" class="facet-open" :aria-expanded="showing"
    :aria-label="t('facet.choose',{title}) + ' · ' + label" @click="showing = true"><template #icon><List /></template>
    <span class="shrink-0 whitespace-nowrap">{{ title }}</span><b><CodeSegments :value="label" dir="auto" /></b><ArrowRight aria-hidden="true" />
  </t-button>
  <component :is="mobile ? PageDialog : 'aside'" :class="mobile ? 'facet-dialog' : 'facet-aside'"
    v-bind="mobile ? {
      modelValue: showing, showClose: false, appendToBody: true, title, width: 'min(460px, 94vw)',
      'onUpdate:modelValue': (v: boolean) => showing = v, onOpened: reveal,
    } : {}">
    <section class="facet-box" :class="{ 'facet-paged': paginated }">
      <header>
        <h2>{{ title }}</h2>
        <TreeExpansionActions v-model="active" :branches="parents" />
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
      <div ref="scroller" class="facet-scroll" role="tree" :aria-label="title" :aria-busy="loading"
        @keydown="focusRow($event, scroller, '[role=treeitem]:not(:disabled)')">
        <div v-if="all && scope === undefined" class="facet-line" :class="{ current: !modelValue }">
          <button type="button" data-id="" role="treeitem" :aria-level="1" :aria-selected="!modelValue" @click="choose('')">
            <AllItems aria-hidden="true" />{{ all }}
          </button>
        </div>
        <t-tree :data="nodes" :keys="{ value:'id', label:'name' }" :filter="filter"
          :expanded="expandedKeys" :actived="modelValue ? [modelValue] : []" activable allow-fold-node-on-filter
          :expand-on-click-node="false" :transition="parents.length > 0 && !query" :hover="false"
          @expand="active = new Set($event.map(String))" @click="({ node }) => !node.disabled && choose(node.data.id)">
          <template #icon="{ node }">
            <button v-if="!node.isLeaf()" type="button" class="facet-disclose" :aria-expanded="node.expanded"
              :aria-label="t('facet.toggle',{ name:node.label })"><ArrowRight /></button>
          </template>
          <template #label="{ node }">
            <div class="facet-line" :class="{ current: modelValue === node.data.id, ancestor: ancestors.has(node.data.id) }">
              <button type="button" role="treeitem" :aria-level="node.getLevel()+1" :data-id="node.data.id"
                :aria-selected="modelValue === node.data.id" :disabled="node.disabled"
                :aria-expanded="node.isLeaf() ? undefined : node.expanded" @keydown.left.right.prevent="navigate($event,node)">
                <component v-if="node.isLeaf()" :is="modelValue === node.data.id ? FolderOpened : Folder" aria-hidden="true" />
                <span><CodeSegments :value="node.label" dir="auto" /><small v-if="node.data.caption">{{ node.data.caption }}</small></span>
                <small v-if="node.data.count !== undefined" class="facet-count">{{ node.data.count }}</small>
              </button>
            </div>
          </template>
          <template #empty><TableEmpty v-if="!loading" /></template>
        </t-tree>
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
.facet-aside { display:flex; flex-direction:column; min-height:0; min-width:0; }
.facet-box { flex-direction:column; min-height:0; padding:0 12px 12px; }
.facet-aside > .facet-paged { flex:1 1 0; }
.facet-box > :is(.facet-search,footer,.facet-scope) { flex:none; }
.facet-box header { padding: 8px 4px; display: flex; flex-wrap: wrap; align-items: center; gap: 8px; flex: none; }
.facet-box h2 { font-size: 16px; margin-inline-end: auto; }
.facet-box header .tree-expansion { order: 1; }
.facet-open, .facet-scope { height: auto; }
.facet-open :deep(.t-button__text), .facet-scope :deep(.t-button__text) { flex: 1; min-width: 0; gap: 4px; white-space: normal; }
.facet-dialog .facet-box header .tree-expansion { order: 0; }
.facet-scope { display: flex; align-items: center; text-align: start; font-size: var(--td-font-size-body-small); padding: 8px;
  border-radius: 8px; background: var(--tint); color: var(--accent); margin-block-end: 4px; overflow-wrap: anywhere; }
.facet-scope:disabled { background: var(--sub); color: var(--muted); cursor: default; }
.facet-scope svg { flex: none; width: 16px; height: 16px; }
.facet-reset { display: inline-flex; align-items: center; gap: 4px; font-size: var(--td-font-size-body-small); margin-inline-start: auto; flex-shrink: 0; }
.facet-scope:hover:enabled .facet-reset { text-decoration: underline; }
.facet-search { padding: 0 0 8px; }
.facet-scroll { overflow: auto; min-height: 0; scroll-padding-block: 8px; }
.facet-paged .facet-scroll { flex: 1 1 0; }
.facet-paged :deep(.pager.compact) { padding-inline: 4px; }
.facet-paged :deep(.pager.compact .t-pagination) { margin-inline: auto 0; }
.facet-scroll p { padding: 12px 8px; font-size: var(--td-font-size-body-small); }
.facet-scroll :deep(.t-tree) {
  --td-comp-margin-xxl:16px; --td-bg-color-container:transparent; --td-bg-color-container-select:transparent;
}
.facet-scroll :deep(.t-tree__item) { height:auto; margin-block-start:4px; border-radius:8px; }
.facet-scroll :deep(.t-tree__item.t-is-active) { background:var(--tint); }
.facet-scroll :deep(.t-tree__label) { margin:0; min-width:0; padding:0; white-space:normal; background:transparent; }
.facet-scroll :deep(.t-tree__icon) { width:auto; }
.facet-scroll :deep(.t-tree__icon:not(:has(button))) { display:none; }
.facet-line { border-radius:8px; display:flex; align-items:center; min-width:0; }
.facet-scroll > .facet-line { margin-block-start:4px; }
.facet-line:hover { background: var(--hover); }
.facet-line:is(:hover,.current) small { color: var(--muted); }
.facet-line.current { background: var(--tint); color: var(--accent); font-weight: 600; }
.facet-line.ancestor { color: var(--accent); }
.facet-line button { min-height: 36px; line-height: 1.38; display: flex; align-items: center; gap: 4px; font-size: var(--td-font-size-body-medium); text-align: start; overflow-wrap: anywhere; border-radius: 8px; }
.facet-line button:focus-visible { outline-offset: -2px; }
.facet-line [role=treeitem] { padding: 4px 8px 4px 4px; min-width: 0; flex: 1; }
.facet-line button span, .facet-open b span { min-width: 0; white-space:normal; word-break:normal; overflow-wrap:break-word; }
.facet-line small { display: block; line-height: 1.35; color: var(--quiet); font-weight: 400; font-size: 11px; }
.facet-count { flex: none; margin-inline-start: auto; white-space: nowrap; font-variant-numeric: tabular-nums; }
.facet-line svg, .facet-open svg { flex: none; width: 16px; height: 16px; }
.facet-disclose { display:grid; place-items:center; width:24px; min-height:36px; border-radius:8px; }
.facet-disclose svg { width: 13px; height: 13px; }
[dir='rtl'] .facet-disclose svg { transform: rotate(180deg); }
.facet-disclose svg { transition:transform var(--motion-fold) var(--ease-standard) }
.facet-disclose[aria-expanded=true] svg { transform: rotate(90deg); }
.facet-box footer { flex: none; margin-top: 8px; border-top: 1px solid var(--hair); }
.facet-open { width: 100%; align-items: center; min-height: 44px; padding: 8px 12px; }
.facet-open b { min-width:0; white-space:normal; color: var(--accent); margin-inline-start: auto; overflow-wrap: anywhere; }
:global(.facet-dialog .t-dialog__header) { display: none; }
:global(.facet-dialog .t-dialog__body) { padding: 0; }
.facet-dialog .facet-box { max-height: min(72dvh, 660px); border: none; background: transparent; }
.facet-dialog .facet-paged { height: min(72dvh, 660px); }
.facet-dialog .facet-line button { min-height: 44px; }
.facet-dialog .facet-disclose { min-width: 36px; }
</style>
