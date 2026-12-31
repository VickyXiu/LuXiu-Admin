<script setup lang="ts">
import { cn } from '../utils/cn'
import { Button as TButton, Drawer as TDrawer, Menu as TMenu } from 'tdesign-vue-next'
import { computed, nextTick, ref, watch } from 'vue'
import { CloseIcon as Close, MenuUnfoldIcon as Expand, MenuFoldIcon as Fold, AppIcon as GridIcon } from 'tdesign-icons-vue-next'
import BrandLogo from '../components/BrandLogo.vue'
import { t } from '../modules/configuration/composables/localeStore'
import { activeTrail, currentItem, menuTrail, personalItem, visitMenu, type MenuNode } from './navigation'
import MenuTree from './MenuTree.vue'

const props = defineProps<{ dark?: boolean; brand?: { title: string; logoUrl: string }; hideAccount?: boolean; home?: string; path: string; nodes: MenuNode[]; rail: boolean; mobile: boolean }>()
const emit = defineEmits<{ navigate: [path: string]; toggle: [] }>()
const showing = defineModel<boolean>('showing', { default: false })
const narrow = computed(() => props.rail && !props.mobile)
const side = ref<HTMLElement>()
const account = computed(() => personalItem())
const trail = computed(() => activeTrail(props.nodes, props.path))
const expanded = ref<string[]>([])

function showCurrent() {
  expanded.value = narrow.value ? [] : trail.value.slice(0, -1).map(node => node.key)
  void nextTick(() => {
    side.value?.querySelector<HTMLElement>(narrow.value ? '.rail-root.active' : '[aria-current=page]')
      ?.scrollIntoView?.({ block: 'nearest' })
  })
}

watch([trail, narrow], showCurrent, { immediate: true })
watch(() => props.mobile, () => { showing.value = false })

// 互斥切换时连同已收起分组的后代一起移出，重新打开只显示当前层。
function expand(values: Array<string | number>) {
  const keys = values.map(String)
  if (narrow.value) { expanded.value = keys; return }
  const added = keys.find(key => !expanded.value.includes(key))
  const closed = expanded.value.findIndex(key => !keys.includes(key))
  expanded.value = added
    ? menuTrail(props.nodes, item => item.key === added).map(item => item.key)
    : closed < 0 ? keys : expanded.value.slice(0, closed)
}

function choose(node: MenuNode) {
  showing.value = false
  visitMenu(node, path => emit('navigate', path))
}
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
      <nav class="sidebar-scroll" :aria-label="t('workspace.navigation')">
        <t-menu :key="narrow ? 'rail' : 'tree'" class="workspace-menu" :width="['100%', '100%']"
          :value="trail.at(-1)?.key ?? ''" :collapsed="narrow" expand-mutex
          :expanded="expanded" @expand="expand">
          <MenuTree :nodes="nodes" :path="path" :expanded="expanded" :rail="narrow" @choose="choose" />
        </t-menu>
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
</template>
