<script setup lang="ts">
import ClearableInput from '../components/ClearableInput.vue'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { ElButton, ElDialog } from 'element-plus'
import { Delete, Right, Search } from '@element-plus/icons-vue'
import { t } from '../modules/localization/locale'
import { destinations, visitMenu, type Destination, type MenuNode } from './navigation'

const props = defineProps<{ menu: MenuNode[]; recent?: Destination[] }>()
const emit = defineEmits<{ navigate: [path: string]; clearRecent: [] }>()
const visible = ref(false)
const query = ref('')
const cursor = ref(0)
const search = ref<InstanceType<typeof ClearableInput>>()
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
    if (document.querySelector('dialog[open],.el-overlay[style*="z-index"]:not([style*="display: none"])') && !visible.value) return
    visible.value = !visible.value
  }
}
function open() {
  query.value = ''
  cursor.value = 0
  void nextTick(() => search.value?.focus())
}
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
  search.value?.focus()
}
onMounted(() => window.addEventListener('keydown', shortcut))
onBeforeUnmount(() => window.removeEventListener('keydown', shortcut))
</script>

<template>
  <el-button text :icon="Search" class="page-finder icon-button" :title="t('workspace.shortcuts')" :aria-label="t('workspace.search')"
    aria-keyshortcuts="Control+k Meta+k" @click="visible = true">
    <span>{{ t('workspace.search') }}</span><kbd dir="ltr">Ctrl K</kbd>
  </el-button>
  <el-dialog v-model="visible" class="jump-dialog" width="min(540px,94vw)" :title="t('workspace.shortcuts')" append-to-body
    @open="open" @opened="search?.focus()">
    <ClearableInput ref="search" v-model="query" :prefix-icon="Search" :placeholder="t('workspace.search')"
      :aria-label="t('workspace.search')" :aria-activedescendant="matches.length ? 'goto-' + cursor : undefined"
      @keydown.down.prevent="move(1)" @keydown.up.prevent="move(-1)" @keydown.enter.prevent="choose(cursor)" />
    <div v-if="!query.trim()" class="recent-heading">
      <strong>{{ t('workspace.recent') }}</strong>
      <el-button v-if="matches.length" link :icon="Delete" @click="clearRecent">{{ t('workspace.clearRecent') }}</el-button>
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
  </el-dialog>
</template>

<style scoped>
.recent-heading { display:flex; align-items:center; justify-content:space-between; gap:8px; margin-top:16px; color:var(--muted); font-size:13px }
.recent-heading + .search-results { margin-block-start:6px }
</style>
