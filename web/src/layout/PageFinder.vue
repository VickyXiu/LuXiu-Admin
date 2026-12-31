<script setup lang="ts">
import { Button as TButton, Dialog as TDialog, Input as TInput } from 'tdesign-vue-next'
import { hasOpenModal } from '../components/PageOverlays'
import { h } from 'vue'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { DeleteIcon as Delete, ArrowRightIcon as Right, SearchIcon as Search } from 'tdesign-icons-vue-next'
import { t } from '../modules/configuration/composables/localeStore'
import { destinations, visitMenu, type Destination, type MenuNode } from './navigation'

const props = defineProps<{ menu: MenuNode[]; recent?: Destination[] }>()
const emit = defineEmits<{ navigate: [path: string]; clearRecent: [] }>()
const visible = ref(false)
const query = ref('')
const cursor = ref(0)
const search = ref<InstanceType<typeof TInput>>()
const results = ref<HTMLElement>()
const matches = computed(() => {
  const needle = query.value.toLocaleLowerCase().trim().replace(/\s+/g, '')
  if (!needle) return props.recent ?? []
  return destinations(props.menu).filter(node =>
    [node.label, node.section, node.path, node.key].join('').toLocaleLowerCase().replace(/\s+/g, '').includes(needle))
})
watch(matches, () => { cursor.value = 0 })
function shortcut(e: KeyboardEvent) {
  if (!e.altKey && (e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'k') {
    e.preventDefault()
    if (!visible.value && hasOpenModal()) return
    visible.value = !visible.value
  }
}
watch(visible, shown => {
  if (!shown) return
  query.value = ''
  cursor.value = 0
  void nextTick(() => search.value?.$el.querySelector("input")?.focus())
})
function move(delta: number) {
  const n = matches.value.length
  if (!n) return
  cursor.value = (cursor.value + delta + n) % n
  results.value?.children[cursor.value]?.scrollIntoView?.({ block: 'nearest' })
}
function choose(index: number) {
  const target = matches.value[index]
  if (!target) return
  visible.value = false
  visitMenu(target, path => emit('navigate', path))
}
function clearRecent() {
  emit('clearRecent')
  search.value?.$el.querySelector("input")?.focus()
}
onMounted(() => window.addEventListener('keydown', shortcut))
onBeforeUnmount(() => window.removeEventListener('keydown', shortcut))
</script>

<template>
  <t-button variant="text" class="page-finder icon-button" :title="t('workspace.shortcuts')" :aria-label="t('workspace.search')"
    aria-keyshortcuts="Control+k Meta+k" @click="visible = true"><template #icon><component :is="Search" /></template>
    <span>{{ t('workspace.search') }}</span><kbd dir="ltr">Ctrl K</kbd>
  </t-button>
  <t-dialog attach="body" placement="center" dialog-class-name="page-dialog" v-model:visible="visible" class="jump-dialog" width="min(540px,94vw)" :header="t('workspace.shortcuts')"
    @opened="search?.$el.querySelector('input')?.focus()" destroy-on-close :footer="false">
    <div @keydown.down.prevent="move(1)" @keydown.up.prevent="move(-1)" @keydown.enter.prevent="choose(cursor)">
      <t-input clearable ref="search" v-model="query" :prefix-icon="() => h(Search)" :placeholder="t('workspace.search')"
      :aria-label="t('workspace.search')" :aria-activedescendant="matches.length ? 'goto-' + cursor : undefined" />
    </div>
    <div v-if="!query.trim()" class="recent-heading">
      <strong>{{ t('workspace.recent') }}</strong>
      <t-button v-if="matches.length" variant="text" @click="clearRecent"><template #icon><component :is="Delete" /></template>{{ t('workspace.clearRecent') }}</t-button>
    </div>
    <div ref="results" class="search-results" role="listbox" :aria-label="t(query.trim() ? 'workspace.search' : 'workspace.recent')">
      <button v-for="(node,index) in matches" :id="'goto-' + index" :key="node.key" role="option" :aria-selected="index === cursor"
        type="button" class="nav-row" :class="{ active: index === cursor }" @pointermove="cursor = index" @click="choose(index)">
        <component :is="node.icon" class="nav-symbol" aria-hidden="true" />
        <span>{{ node.label }}<small>{{ node.section }}</small></span>
        <Right v-if="index === cursor" class="nav-chevron" aria-hidden="true" />
      </button>
    </div>
    <p v-if="!matches.length" class="muted">{{ t(query.trim() ? 'workspace.noResults' : 'workspace.noRecent') }}</p>
  </t-dialog>
</template>

<style scoped>
.recent-heading { display:flex; align-items:center; justify-content:space-between; gap:8px; margin-top:16px; color:var(--muted); font-size:13px }
.recent-heading + .search-results { margin-block-start:8px }
</style>
