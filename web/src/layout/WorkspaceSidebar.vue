<script setup lang="ts">
import { cn } from '../utils/cn'
import { Button as TButton, Drawer as TDrawer, Menu as TMenu } from 'tdesign-vue-next'
import { computed, nextTick, ref, watch } from 'vue'
import { CloseIcon as Close, MenuUnfoldIcon as Expand, MenuFoldIcon as Fold, AppIcon as GridIcon } from 'tdesign-icons-vue-next'
import BrandLogo from '../components/BrandLogo.vue'
import { t } from '../modules/configuration/composables/localeStore'
import { activeTrail, currentItem, menuTrail, personalItem, visitMenu, type MenuNode } from './navigation'
import DomainRail from './DomainRail.vue'
import MenuTree from './MenuTree.vue'

const props = defineProps<{ split?: boolean; dark?: boolean; brand?: { title: string; logoUrl: string }; hideAccount?: boolean; home?: string; path: string; activePath?: string; nodes: MenuNode[]; rail: boolean; mobile: boolean }>()
const emit = defineEmits<{ navigate: [path: string]; toggle: [] }>()
const showing = defineModel<boolean>('showing', { default: false })
const split = computed(() => props.split && !props.mobile)
const narrow = computed(() => props.rail && !props.mobile && !split.value)
const selectedDomain = ref('')
// 子页可沿用父菜单高亮，页签切换仍按真实路径清除手动预览的域。
const highlighted = computed(() => props.activePath ?? props.path)
const primary = computed(() => props.nodes.find(node => node.key === selectedDomain.value)
  ?? activeTrail(props.nodes, highlighted.value)[0] ?? props.nodes[0])
const visibleNodes = computed(() => {
  if (!split.value) return props.nodes
  const domain = primary.value
  return domain?.children ?? (domain ? [domain] : [])
})
watch([() => props.path, split], () => { selectedDomain.value = '' })
function selectDomain(node: MenuNode) {
  if (node.children?.length) {
    selectedDomain.value = node.key
    if (props.rail) emit('toggle')
  } else choose(node)
}
function homePage() {
  choose({ key: 'home', path: props.home ?? '/home', label: t('workbench.home.title'), icon: GridIcon })
}
const side = ref<HTMLElement>()
const account = computed(() => personalItem())
const trail = computed(() => activeTrail(visibleNodes.value, highlighted.value))
const expanded = ref<string[]>([])

function showCurrent() {
  expanded.value = narrow.value ? [] : trail.value.slice(0, -1).map(node => node.key)
  void nextTick(() => {
    side.value?.querySelector<HTMLElement>(narrow.value ? '.rail-root.active' : '[aria-current=page]')
      ?.scrollIntoView?.({ block: 'nearest' })
  })
}

watch([trail, narrow, () => props.rail], showCurrent, { immediate: true })
watch(() => props.mobile, () => { showing.value = false })

// 互斥切换时连同已收起分组的后代一起移出，重新打开只显示当前层。
function expand(values: Array<string | number>) {
  const keys = values.map(String)
  if (narrow.value) { expanded.value = keys; return }
  const added = keys.find(key => !expanded.value.includes(key))
  const closed = expanded.value.findIndex(key => !keys.includes(key))
  expanded.value = added
    ? menuTrail(visibleNodes.value, item => item.key === added).map(item => item.key)
    : closed < 0 ? keys : expanded.value.slice(0, closed)
}

function choose(node: MenuNode) {
  showing.value = false
  if (node.path === props.path) selectedDomain.value = ''
  visitMenu(node, path => emit('navigate', path))
}
</script>

<template>
  <component :is="props.mobile ? TDrawer : 'aside'" :class="cn('workspace-sidebar min-w-0', split && 'split-sidebar', narrow && 'is-rail', dark && 'dark-sidebar')"
    v-bind="props.mobile ? {
      visible: showing, closeBtn: false, footer: false, placement:'left', size: 'min(420px, 94vw)',
      header: false, destroyOnClose: true,
      'onUpdate:visible': (open: boolean) => showing = open, onOpened: showCurrent,
    } : {}">
    <DomainRail v-if="split" :brand="brand" :nodes="nodes" :active="primary?.key" :path="highlighted" :collapsed="rail"
      @home="homePage" @choose="selectDomain" @navigate="choose" @expand="emit('toggle')" />
    <div v-if="!split || !rail" ref="side" class="sidebar-frame">
      <div v-if="split" class="sidebar-brand domain-title">
        <strong dir="auto">{{ primary?.label || t('workspace.navigation') }}</strong>
      </div>
      <div v-else class="sidebar-brand" :class="{ 'classic-brand': !mobile && !narrow }">
        <button v-if="!narrow" type="button" :aria-label="brand?.title || t('workspace.navigation')" class="home-logo" @click="homePage">
          <BrandLogo v-bind="brand" :wrap="!mobile" />
        </button>
        <t-button variant="text" class="icon-button sidebar-toggle"
          :aria-label="t(mobile ? 'common.close' : rail ? 'workspace.expand' : 'workspace.collapse')"
          :title="t(mobile ? 'common.close' : rail ? 'workspace.expand' : 'workspace.collapse')"
          @click="mobile ? showing = false : emit('toggle')"><template #icon><component :is="mobile ? Close : rail ? Expand : Fold" /></template></t-button>
      </div>
      <nav :key="split ? primary?.key : ''" class="sidebar-scroll" :aria-label="split ? primary?.label : t('workspace.navigation')">
        <t-menu :key="narrow ? 'rail' : 'tree'" class="workspace-menu" :width="['100%', '100%']"
          :value="trail.at(-1)?.key ?? ''" :collapsed="narrow" expand-mutex
          :expanded="expanded" @expand="expand">
          <MenuTree :nodes="visibleNodes" :path="highlighted" :expanded="expanded" :rail="narrow" @choose="choose" />
        </t-menu>
      </nav>
      <footer v-if="!hideAccount || split" class="sidebar-foot">
        <button v-if="!hideAccount" type="button" class="nav-row" :aria-label="account.label" :title="account.label"
          :class="{ active: currentItem(account, path) }" @click="choose(account)">
          <component :is="account.icon" class="nav-symbol" aria-hidden="true" /><span v-if="!narrow">{{ account.label }}</span>
          <span v-else class="rail-hint">{{ account.label }}</span>
        </button>
        <t-button v-if="split" variant="text" theme="default" class="sidebar-toggle collapse-domain" @click="emit('toggle')">
          <template #icon><Fold /></template>{{ t('workspace.collapse') }}
        </t-button>
      </footer>
    </div>
  </component>
</template>
